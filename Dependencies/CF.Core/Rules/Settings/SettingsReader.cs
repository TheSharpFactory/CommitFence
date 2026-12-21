using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using CF.Core.Code;
using CF.Core.Setup;

namespace CF.Core.Rules.Settings;

/// <summary>
/// Reads the text of commitfence.json strictly: an unknown key, a key given twice, a wrong type or value, or broken
/// JSON is refused with its line and column. It reads text and touches no file.
/// </summary>
public sealed class SettingsReader
{
    // the first version that accepts the $schema key
    private static string SchemaKeyVersion { get; } = "1.0.0.7";

    // the first version that accepts a shared rule file named by extends, and an on/off entry for a shared rule
    private static string SharedFileVersion { get; } = "1.0.0.8";

    private static string ComparisonObjectVersion { get; } = "1.0.0.6";

    // the first release that accepts the excludeFolders key: the release after 1.0.0.21, which rejects it as unknown
    private static string ExcludeFoldersRelease { get; } = "1.0.0.22";

    // what a file with excluded folders requires: the first release that reads the key, or, for a build of the source
    // made before that release and still numbered as the release before it, this build's own version, so that such a
    // build never refuses the files it saves
    private static string ExcludeFoldersVersion { get; } = RequiredByThisBuild(ExcludeFoldersRelease);

    private readonly IReadOnlyList<ILanguage> _languages;

    /// <summary>
    /// Creates a reader that checks rules against the catalogs of these languages.
    /// </summary>
    /// <param name="languages">The languages whose catalogs define valid rules.</param>
    public SettingsReader(IReadOnlyList<ILanguage> languages)
    {
        _languages = languages;
    }

    /// <summary>
    /// The settings the text holds. Throws a <see cref="SettingsException" /> when the text is wrong.
    /// </summary>
    /// <param name="text">The complete settings JSON.</param>
    /// <returns>The file's settings and its own rules in effect.</returns>
    public RuleSettings Read(string text)
    {
        return Read(text, null);
    }

    /// <summary>
    /// The settings the text holds, with the rules of the shared files it extends read through the loader and merged in.
    /// Without a loader the shared files are not read: the rules in effect are then the file's own whole rules.
    /// </summary>
    internal RuleSettings Read(string text, SharedFileLoader loader)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var positions = new SettingsScanner(bytes).Scan();

        positions.RejectNulls();
        var file = Deserialize(bytes, positions);

        RejectUnknownKeys(file, positions);

        return BuildSettings(file, positions, loader);
    }

    /// <summary>
    /// The rules of a shared rule file. Such a file holds rules only (and <c>$schema</c> and <c>requires</c>): the keys
    /// <c>structure</c>, <c>strictness</c> and <c>extends</c> are refused, so a shared file never extends another.
    /// </summary>
    internal SharedRuleFile ReadShared(string text, string path, string fullPath)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var positions = new SettingsScanner(bytes).Scan();

        positions.RejectNulls();
        var file = Deserialize(bytes, positions);

        RejectUnknownKeys(file, positions);
        RejectKeysOfRepositoryFiles(file, positions);
        CheckRequires(file, positions);
        var entries = BuildEntries(file, positions);
        var rules = new List<RuleDefinition>();

        for(var i = 0; i < entries.Count; i++)
        {
            if(entries[i].IsSwitch)
                throw positions.ErrorAt("rules[" + i + "]", "A shared rule file holds whole rules; an entry with only an id and 'enabled' belongs in the repository's own file.");

            rules.Add(entries[i].Rule.FromSharedFile(path));
        }

        return new SharedRuleFile(path, fullPath, file.Requires, rules);
    }

    /// <summary>
    /// The paths in the extends key, read leniently like <see cref="ReadRequires" />. Nothing is returned when the text is
    /// broken or the key is not a list of texts.
    /// </summary>
    /// <param name="text">The settings JSON to read.</param>
    /// <returns>The shared file paths in order, or an empty list when unavailable.</returns>
    public static IReadOnlyList<string> ReadExtends(string text)
    {
        try
        {
            var file = JsonSerializer.Deserialize(text, SettingsJsonContext.Default.SettingsRequirementDto);

            if(file == null || file.Extends.ValueKind != JsonValueKind.Array)
                return System.Array.Empty<string>();

            var paths = new List<string>();

            foreach(var item in file.Extends.EnumerateArray())
            {
                if(item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
                    return System.Array.Empty<string>();

                paths.Add(item.GetString());
            }

            return paths;
        }
        catch(JsonException)
        {
            return System.Array.Empty<string>();
        }
    }

    /// <summary>
    /// The value of the requires key, read leniently: nothing else in the text is interpreted, so a file written for a
    /// newer version still gives its answer.
    /// </summary>
    /// <remarks>
    /// Returns nothing when the text is broken, has no such key, or the value is not a version; the strict read says
    /// what is wrong.
    /// </remarks>
    /// <param name="text">The settings JSON to read.</param>
    /// <returns>The required version as written, or null when unavailable.</returns>
    public static string ReadRequires(string text)
    {
        try
        {
            var file = JsonSerializer.Deserialize(text, SettingsJsonContext.Default.SettingsRequirementDto);

            if(file == null || file.Requires.ValueKind != JsonValueKind.String)
                return null;

            var requires = file.Requires.GetString();

            return requires != null && VersionRequirement.IsValid(requires) ? requires : null;
        }
        catch(JsonException)
        {
            return null;
        }
    }

    internal string HigherFeatureVersion(RuleSettings settings)
    {
        var minimum = settings.Requires == null ? null : ProductVersion.TryParse(settings.Requires);
        var raised = (string)null;

        foreach(var required in FeatureVersions(settings))
        {
            var version = ProductVersion.TryParse(required);

            if(minimum != null && minimum.CompareTo(version) >= 0)
                continue;

            minimum = version;
            raised = required;
        }

        return raised;
    }

    private IEnumerable<string> FeatureVersions(RuleSettings settings)
    {
        if(settings.Schema != null)
            yield return SchemaKeyVersion;

        if(settings.Extends.Count > 0 || ContainsSwitch(settings.Entries))
            yield return SharedFileVersion;

        if(settings.ExcludeFolders.Count > 0)
            yield return ExcludeFoldersVersion;

        // the shared files' rules are the shared files' own business: each says what it requires
        foreach(var entry in settings.Entries)
        {
            if(entry.IsSwitch)
                continue;

            foreach(var version in FeatureVersions(entry.Rule))
            {
                yield return version;
            }
        }
    }

    private static string RequiredByThisBuild(string release)
    {
        var attribute = typeof(SettingsReader).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        var own = attribute == null ? null : ProductVersion.TryParseOwn(attribute.InformationalVersion);

        if(own == null || own.CompareTo(ProductVersion.TryParse(release)) >= 0)
            return release;

        return own.ToString();
    }

    private static bool ContainsSwitch(IReadOnlyList<RuleEntry> entries)
    {
        foreach(var entry in entries)
        {
            if(entry.IsSwitch)
                return true;
        }

        return false;
    }

    private IEnumerable<string> FeatureVersions(RuleDefinition rule)
    {
        var language = RuleLanguages.Find(_languages, rule.Language);
        var artifact = language == null ? null : language.Catalog.FindArtifactType(rule.ArtifactType);

        if(artifact != null && artifact.RuleVersion != null)
            yield return artifact.RuleVersion;

        foreach(var condition in rule.Where.Concat(rule.Require))
        {
            if(RuleComparisons.ObjectKey(condition.Comparison) != null)
                yield return ComparisonObjectVersion;

            var property = artifact == null ? null : artifact.FindProperty(condition.PropertyName);

            if(property != null && property.RuleVersion != null)
                yield return property.RuleVersion;
        }
    }

    private static SettingsFileDto Deserialize(byte[] bytes, JsonPositions positions)
    {
        try
        {
            var file = JsonSerializer.Deserialize(bytes, SettingsJsonContext.Default.SettingsFileDto);

            if(file == null)
                throw positions.ErrorAt(string.Empty, "The file must hold one JSON object.");

            return file;
        }
        catch(JsonException exception)
        {
            throw WrongType(exception, positions);
        }
    }

    private static SettingsException WrongType(JsonException exception, JsonPositions positions)
    {
        var errorPath = exception.Path;
        var path = (errorPath == null ? "$" : errorPath).TrimStart('$').TrimStart('.');

        if(path.Length == 0)
            return positions.ErrorAt(path, "The file must hold one JSON object.");

        var message = $"The value of '{path}' has the wrong type.";
        var error = positions.ErrorAt(path, message);

        if(error.Line.HasValue)
            return error;

        var line = exception.LineNumber;
        var column = exception.BytePositionInLine;

        return positions.ErrorAtLine(line.HasValue ? line.Value : 0, column.HasValue ? column.Value : 0, message);
    }

    private static void RejectUnknownKeys(SettingsFileDto file, JsonPositions positions)
    {
        if(file.UnknownKeys == null)
            return;

        foreach(var key in file.UnknownKeys.Keys)
        {
            throw positions.ErrorAt(JsonPositions.Join(string.Empty, key), $"The key '{key}' is not known in the settings file.");
        }
    }

    private static void RejectKeysOfRepositoryFiles(SettingsFileDto file, JsonPositions positions)
    {
        if(file.Extends != null)
            throw positions.ErrorAt("extends", "A shared rule file cannot extend another file; only the repository's commitfence.json has 'extends'.");

        if(file.Structure != null)
            throw positions.ErrorAt("structure", "A shared rule file holds rules only; 'structure' belongs in the repository's commitfence.json.");

        if(file.Strictness.ValueKind != JsonValueKind.Undefined)
            throw positions.ErrorAt("strictness", "A shared rule file holds rules only; 'strictness' belongs in the repository's commitfence.json.");

        if(file.ExcludeFolders != null)
            throw positions.ErrorAt("excludeFolders", "A shared rule file holds rules only; 'excludeFolders' belongs in the repository's commitfence.json.");
    }

    private static void CheckRequires(SettingsFileDto file, JsonPositions positions)
    {
        if(file.Requires != null && !VersionRequirement.IsValid(file.Requires))
            throw positions.ErrorAt("requires", $"The value of 'requires' must be a version of one to four numbers separated by dots, such as 1.0.0.0, not '{file.Requires}'.");
    }

    private RuleSettings BuildSettings(SettingsFileDto file, JsonPositions positions, SharedFileLoader loader)
    {
        CheckRequires(file, positions);
        var extends = ReadExtendsKey(file, positions);
        var entries = BuildEntries(file, positions);
        var shared = ReadSharedFiles(extends, loader, positions);
        RuleLayers layers;

        try
        {
            layers = RuleMerge.Merge(extends, shared, entries);
        }
        catch(SettingsException exception)
        {
            throw positions.ErrorAt("extends", exception.Message);
        }

        var structure = new StructureReader(positions).Read(file.Structure, "structure");

        return new RuleSettings(layers)
        {
            Requires = file.Requires,
            Structure = structure,
            ConfiguredStrictness = new StrictnessReader(positions).Read(file.Strictness),
            Schema = file.Schema,
            ExcludeFolders = ReadExcludeFolders(file, positions)
        };
    }

    private static List<string> ReadExcludeFolders(SettingsFileDto file, JsonPositions positions)
    {
        var folders = new List<string>();

        if(file.ExcludeFolders == null)
            return folders;

        var seen = new HashSet<string>(System.StringComparer.Ordinal);

        for(var i = 0; i < file.ExcludeFolders.Count; i++)
        {
            var path = "excludeFolders[" + i + "]";
            var folder = NormalizedFolderAt(file.ExcludeFolders[i], path, positions);

            if(!seen.Add(folder))
                throw positions.ErrorAt(path, $"The excluded folder '{folder}' is named twice.");

            folders.Add(folder);
        }

        return folders;
    }

    private static string NormalizedFolderAt(string folder, string path, JsonPositions positions)
    {
        try
        {
            return RuleSettings.NormalizeExcludedFolder(folder);
        }
        catch(System.ArgumentException exception)
        {
            throw positions.ErrorAt(path, exception.Message);
        }
    }

    private static List<string> ReadExtendsKey(SettingsFileDto file, JsonPositions positions)
    {
        var extends = file.Extends == null ? new List<string>() : file.Extends;
        var seen = new HashSet<string>(System.StringComparer.Ordinal);

        for(var i = 0; i < extends.Count; i++)
        {
            var path = "extends[" + i + "]";

            if(string.IsNullOrWhiteSpace(extends[i]))
                throw positions.ErrorAt(path, "An 'extends' entry must be the path of a shared rule file.");

            if(!seen.Add(extends[i]))
                throw positions.ErrorAt(path, $"The shared rule file '{extends[i]}' is named twice.");
        }

        return extends;
    }

    private static List<SharedRuleFile> ReadSharedFiles(List<string> extends, SharedFileLoader loader, JsonPositions positions)
    {
        var shared = new List<SharedRuleFile>();

        if(loader == null)
            return shared;

        for(var i = 0; i < extends.Count; i++)
        {
            try
            {
                shared.Add(loader.Load(extends[i]));
            }
            catch(SettingsException exception)
            {
                throw positions.ErrorAt("extends[" + i + "]", exception.Message);
            }
        }

        return shared;
    }

    private List<RuleEntry> BuildEntries(SettingsFileDto file, JsonPositions positions)
    {
        var builder = new RuleBuilder(_languages, positions);
        var entries = new List<RuleEntry>();
        var dtos = file.Rules == null ? new List<RuleDto>() : file.Rules;

        for(var i = 0; i < dtos.Count; i++)
        {
            var path = "rules[" + i + "]";
            var dto = (RuleDto)dtos[i];

            if(dto == null)
                throw positions.ErrorAt(path, "A rule must be a JSON object.");

            var entry = BuildEntry(dto, path, builder, positions);

            RejectDuplicateId(entries, entry.Id, path, positions);
            entries.Add(entry);
        }

        return entries;
    }

    private static RuleEntry BuildEntry(RuleDto dto, string path, RuleBuilder builder, JsonPositions positions)
    {
        if(!dto.IsSwitch)
            return RuleEntry.ForRule(builder.Build(dto, path));

        if(string.IsNullOrWhiteSpace(dto.Id))
            throw positions.ErrorAt(JsonPositions.Join(path, "id"), "The key 'id' must not be empty.");

        return RuleEntry.ForSwitch(dto.Id, dto.Enabled.Value);
    }

    private static void RejectDuplicateId(List<RuleEntry> earlier, string id, string path, JsonPositions positions)
    {
        foreach(var candidate in earlier)
        {
            if(string.CompareOrdinal(candidate.Id, id) == 0)
                throw positions.ErrorAt(path + ".id", $"The rule id '{id}' is already used by an earlier rule.");
        }
    }
}