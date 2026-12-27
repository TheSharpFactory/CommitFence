using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Rules.Settings;
using CF.Core.Structure;

namespace CF.Core.Rules;

/// <summary>
/// What the settings file holds, once read and checked.
/// </summary>
/// <remarks>
/// The repository's own entries and the rules in effect are kept apart: <see cref="Entries" /> is what the file holds and
/// what a save writes back, <see cref="Rules" /> is what a review runs, after the shared files named by
/// <see cref="Extends" /> are merged in.
/// </remarks>
public sealed class RuleSettings
{
    // The separator of the fields of a described rule: no text of a rule holds it, so two rules that differ anywhere (a
    // condition, a path, the severity, the words) describe differently.
    private static char Separator { get; } = '\u001f';

    // the prefix that lets an excluded folder's literal path stand at any depth, the root included
    private static string AnyDepthPrefix { get; } = "**/";

    private readonly RuleLayers _layers;

    /// <summary>
    /// Creates the settings of a file with no shared files: every rule is the file's own.
    /// </summary>
    /// <param name="rules">The file's rules, in order.</param>
    public RuleSettings(IReadOnlyList<RuleDefinition> rules)
        : this(RuleLayers.Local(rules))
    {
    }

    internal RuleSettings(RuleLayers layers)
    {
        _layers = layers;
        Rules = layers.Rules;
        ActiveRules = EnabledRules(layers.Rules);
    }

    private static List<RuleDefinition> EnabledRules(IReadOnlyList<RuleDefinition> rules)
    {
        var enabled = new List<RuleDefinition>();

        foreach(var rule in rules)
        {
            if(rule.Enabled)
                enabled.Add(rule);
        }

        return enabled;
    }

    /// <summary>The strictness in force, including the default when no key was written.</summary>
    public Strictness Strictness
    {
        get { return ConfiguredStrictness == null ? Strictness.Standard : ConfiguredStrictness; }
    }

    /// <summary>The strictness explicitly written in the settings file, if any.</summary>
    public Strictness ConfiguredStrictness { get; init; }

    /// <summary>The address of the JSON schema the file names for editors, as written; nothing when the file has no $schema key.</summary>
    public string Schema { get; init; }

    /// <summary>
    /// The lowest version of the product the repository accepts, as written; nothing when not stated.
    /// </summary>
    public string Requires { get; init; }

    /// <summary>
    /// The rules in effect, in order: the shared files' rules in the order of <see cref="Extends" />, then the
    /// repository's own, each with its changes applied.
    /// </summary>
    public IReadOnlyList<RuleDefinition> Rules { get; }

    /// <summary>
    /// The rules that are on, in the order of <see cref="Rules" />: the ones a review runs.
    /// </summary>
    public IReadOnlyList<RuleDefinition> ActiveRules { get; }

    /// <summary>
    /// The paths of the shared rule files, as the file writes them; empty when it extends nothing.
    /// </summary>
    public IReadOnlyList<string> Extends
    {
        get { return _layers.Extends; }
    }

    /// <summary>
    /// What the repository's file holds of its own: whole rules and on/off entries, in the order of the file. This is all a
    /// save writes, and never a shared rule.
    /// </summary>
    public IReadOnlyList<RuleEntry> Entries
    {
        get { return _layers.Entries; }
    }

    /// <summary>
    /// The shared files that were read, in the order of <see cref="Extends" />; empty when the settings were read without
    /// them.
    /// </summary>
    public IReadOnlyList<SharedRuleFile> SharedFiles
    {
        get { return _layers.SharedFiles; }
    }

    /// <summary>
    /// What the merge of shared and own rules found worth saying, such as an on/off entry for a rule no shared file has.
    /// </summary>
    public IReadOnlyList<string> Notes
    {
        get { return _layers.Notes; }
    }

    /// <summary>
    /// The structure rules: modules and the directions between them; empty when the file has no structure part.
    /// </summary>
    public StructureRules Structure { get; init; }

    /// <summary>
    /// The folders of the repository that every review leaves out, normalized: forward slashes, no trailing slash, each a
    /// literal path relative to the repository or <c>**/</c> before one for that path at any depth. They apply to
    /// <c>review --all</c>, <c>--files</c> (even for a file it names), <c>--staged</c>, <c>--unstaged</c>, <c>--push</c> and
    /// <c>--base</c>, to the Git hooks and to the reviews in the app. Empty when the file names none.
    /// </summary>
    public IReadOnlyList<string> ExcludeFolders { get; internal init; } = Array.Empty<string>();

    /// <summary>
    /// The folder written as it is kept: backslashes become forward slashes and one trailing slash is dropped. Throws an
    /// <see cref="ArgumentException" /> when the folder is empty, rooted, names a drive, has an empty, <c>.</c> or
    /// <c>..</c> segment, or holds a wildcard other than a leading <c>**/</c>.
    /// </summary>
    /// <param name="folder">The folder as a person or the file wrote it.</param>
    /// <returns>The normalized folder.</returns>
    public static string NormalizeExcludedFolder(string folder)
    {
        if(folder == null)
            throw new ArgumentException("The excluded folder is missing; give a folder path relative to the repository.");

        var normalized = folder.Replace('\\', '/');

        if(normalized.EndsWith('/'))
            normalized = normalized.AsSpan(0, normalized.Length - 1).ToString();

        var problem = FolderProblem(normalized.AsSpan());

        if(problem != null)
            throw new ArgumentException($"The excluded folder '{folder}' {problem}");

        return normalized;
    }

    private static string FolderProblem(ReadOnlySpan<char> folder)
    {
        if(folder.IsWhiteSpace())
            return "is empty; give a folder path relative to the repository.";

        if(folder[0] == '/')
            return "is rooted; give a folder path relative to the repository.";

        if(folder.Length > 1 && folder[1] == ':')
            return "names a drive; give a folder path relative to the repository.";

        var literal = folder;

        if(folder.SequenceEqual(AnyDepthPrefix.AsSpan(0, 2)))
            return "has no folder after '**/'.";

        if(folder.StartsWith(AnyDepthPrefix.AsSpan(), StringComparison.Ordinal))
            literal = folder.Slice(AnyDepthPrefix.Length);

        if(literal.IsWhiteSpace())
            return "has no folder after '**/'.";

        if(literal.IndexOfAny('*', '?') >= 0)
            return "holds a wildcard; only a leading '**/' is allowed, before a literal path.";

        return SegmentProblem(literal);
    }

    private static string SegmentProblem(ReadOnlySpan<char> literal)
    {
        while(true)
        {
            var slash = literal.IndexOf('/');
            var segment = slash < 0 ? literal : literal.Slice(0, slash);

            if(segment.Length == 0)
                return "has an empty segment.";

            if(segment.SequenceEqual(".".AsSpan()) || segment.SequenceEqual("..".AsSpan()))
                return "has a '.' or '..' segment; give the path without it.";

            if(slash < 0)
                return null;

            literal = literal.Slice(slash + 1);
        }
    }

    /// <summary>
    /// The same settings with other excluded folders, each normalized as <see cref="NormalizeExcludedFolder" /> does.
    /// Throws an <see cref="ArgumentException" /> for a folder that is not valid or a folder named twice.
    /// </summary>
    /// <param name="folders">The folders to exclude, in order; empty to exclude none.</param>
    /// <returns>A copy of the settings with the excluded folders replaced.</returns>
    public RuleSettings WithExcludeFolders(IReadOnlyList<string> folders)
    {
        if(folders == null)
            throw new ArgumentException("The excluded folders must be a list; give an empty one to exclude none.");

        return new RuleSettings(_layers)
        {
            Requires = Requires,
            Structure = Structure,
            ConfiguredStrictness = ConfiguredStrictness,
            Schema = Schema,
            ExcludeFolders = NormalizeExcludedFolders(folders)
        };
    }

    private static List<string> NormalizeExcludedFolders(IReadOnlyList<string> folders)
    {
        var normalized = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach(var folder in folders)
        {
            var kept = NormalizeExcludedFolder(folder);

            if(!seen.Add(kept))
                throw new ArgumentException($"The excluded folder '{kept}' is named twice.");

            normalized.Add(kept);
        }

        return normalized;
    }

    /// <summary>
    /// The rule in effect with this identifier, or nothing.
    /// </summary>
    /// <param name="id">The identifier of the rule.</param>
    /// <returns>The effective rule, or null if the identifier is absent.</returns>
    public RuleDefinition FindRule(string id)
    {
        foreach(var rule in Rules)
        {
            if(string.CompareOrdinal(rule.Id, id) == 0)
                return rule;
        }

        return null;
    }

    /// <summary>
    /// The same settings with other entries of the repository's own: the shared files are kept and merged again.
    /// </summary>
    /// <param name="entries">The repository's own entries.</param>
    /// <returns>A copy of the settings with the entries merged again.</returns>
    public RuleSettings WithEntries(IReadOnlyList<RuleEntry> entries)
    {
        return new RuleSettings(RuleMerge.Merge(Extends, SharedFiles, entries))
        {
            Requires = Requires,
            Structure = Structure,
            ConfiguredStrictness = ConfiguredStrictness,
            Schema = Schema,
            ExcludeFolders = ExcludeFolders
        };
    }

    /// <summary>
    /// The same settings with other structure rules.
    /// </summary>
    /// <param name="structure">The new structure rules.</param>
    /// <returns>A copy of the settings with the structure rules replaced.</returns>
    public RuleSettings WithStructure(StructureRules structure)
    {
        return new RuleSettings(_layers)
        {
            Requires = Requires,
            Structure = structure,
            ConfiguredStrictness = ConfiguredStrictness,
            Schema = Schema,
            ExcludeFolders = ExcludeFolders
        };
    }

    /// <summary>
    /// The same settings with another strictness written; nothing removes the key.
    /// </summary>
    /// <param name="strictness">The strictness to write.</param>
    /// <returns>A copy of the settings with the strictness replaced.</returns>
    public RuleSettings WithStrictness(Strictness strictness)
    {
        return new RuleSettings(_layers)
        {
            Requires = Requires,
            Structure = Structure,
            ConfiguredStrictness = strictness,
            Schema = Schema,
            ExcludeFolders = ExcludeFolders
        };
    }

    internal bool HasSameRulesAs(RuleSettings other)
    {
        return Extends.SequenceEqual(other.Extends, StringComparer.Ordinal)
            && string.CompareOrdinal(Describe(Entries), Describe(other.Entries)) == 0
            && string.CompareOrdinal(Describe(Rules), Describe(other.Rules)) == 0
            && SameFolders(ExcludeFolders, other.ExcludeFolders);
    }

    private static bool SameFolders(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if(left.Count != right.Count)
            return false;

        for(var i = 0; i < left.Count; i++)
        {
            if(string.CompareOrdinal(left[i], right[i]) != 0)
                return false;
        }

        return true;
    }

    private static string Describe(IReadOnlyList<RuleEntry> entries)
    {
        var parts = new List<string>();

        foreach(var entry in entries)
        {
            parts.Add(entry.IsSwitch ? $"switch{Separator}{entry.Id}{Separator}{entry.SwitchedOn}" : "rule" + Separator + Describe(entry.Rule));
        }

        return string.Join("\n", parts);
    }

    private static string Describe(IReadOnlyList<RuleDefinition> rules)
    {
        var parts = new List<string>();

        foreach(var rule in rules)
        {
            parts.Add(Describe(rule));
        }

        return string.Join("\n", parts);
    }

    private static string Describe(RuleDefinition rule)
    {
        var fields = new List<string>
        {
            rule.Id, rule.Language, rule.ArtifactType, rule.Severity.ToString(), rule.Title, rule.Forbid.ToString(), rule.Enabled.ToString(),
            rule.Message == null ? "(no message)" : rule.Message, rule.Why == null ? "(no why)" : rule.Why, rule.SharedFrom == null ? "(own)" : rule.SharedFrom, "where", Describe(rule.Where), "require", Describe(rule.Require), "paths"
        };

        fields.AddRange(rule.Paths);
        return string.Join(Separator, fields);
    }

    private static string Describe(IReadOnlyList<RuleCondition> conditions)
    {
        var parts = new List<string>();

        foreach(var condition in conditions)
        {
            var values = new List<string>();

            foreach(var value in condition.ExpectedValues)
            {
                values.Add($"{value.Type}:{value}");
            }

            parts.Add($"{condition.PropertyName} {condition.Comparison} [{string.Join(", ", values)}] list={condition.IsList}");
        }

        return string.Join("; ", parts);
    }
}