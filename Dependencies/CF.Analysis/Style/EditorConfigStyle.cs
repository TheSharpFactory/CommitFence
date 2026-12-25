using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Reads what a chain of .editorconfig files says about the style checks for a source file, the way the SDK's analyzers
/// read it. Nothing is read from disk.
/// </summary>
/// <remarks>
/// The compiler's parser does not tell where a value came from. So each section line whose key can decide a check is
/// given to it with a mark in front of that key, which names the file, the section and the line: the compiler's section
/// matching then hands back each line that applies, not just the last one. The other section lines are left out. The
/// caller gives the files of one folder's chain, outermost first, none from above the repository's folder. A file that
/// says root = true discards the ones before it.
/// </remarks>
internal sealed class EditorConfigStyle
{
    private static string Marker { get; } = "cf.";
    private static string BlankLinesKey { get; } = "dotnet_style_allow_multiple_blank_lines_experimental";
    private static string NamespaceKey { get; } = "csharp_style_namespace_declarations";
    private static string UsingKey { get; } = "csharp_using_directive_placement";
    private static string ModifiersKey { get; } = "csharp_preferred_modifier_order";
    private static string BlankLinesId { get; } = "IDE2000";
    private static string BlockNamespaceId { get; } = "IDE0160";
    private static string FileNamespaceId { get; } = "IDE0161";
    private static string UsingId { get; } = "IDE0065";
    private static string ModifiersId { get; } = "IDE0036";
    private static string CategoryKey { get; } = "dotnet_analyzer_diagnostic.category-Style.severity";
    private static string GeneralKey { get; } = "dotnet_analyzer_diagnostic.severity";
    private static string GeneratedKey { get; } = "generated_code";
    private static string PreambleConfig { get; } = "/preamble/.editorconfig";
    private static string PreambleSource { get; } = "/preamble/source.cs";
    private static string Unset { get; } = "unset";

    /// <summary>The keys that can decide a check.</summary>
    private static string[] Keys { get; } = new string[]
    {
        BlankLinesKey,
        NamespaceKey,
        UsingKey,
        ModifiersKey,
        SeverityKeyOf(BlankLinesId),
        SeverityKeyOf(BlockNamespaceId),
        SeverityKeyOf(FileNamespaceId),
        SeverityKeyOf(UsingId),
        SeverityKeyOf(ModifiersId),
        CategoryKey,
        GeneralKey,
        GeneratedKey
    };

    private readonly IReadOnlyList<ProjectFileText> _configs;
    private readonly List<TextLineCollection> _lines = new List<TextLineCollection>();
    private readonly AnalyzerConfigSet _set;

    // by the list as the preference writes it: most files of a repository share one
    private readonly Dictionary<string, ModifierOrder> _orders = new Dictionary<string, ModifierOrder>(StringComparer.Ordinal);

    public EditorConfigStyle(IReadOnlyList<ProjectFileText> configs)
    {
        var marked = new List<AnalyzerConfig>();

        _configs = configs;

        for(var i = 0; i < configs.Count; i++)
        {
            var lines = SourceText.From(configs[i].Text).Lines;

            _lines.Add(lines);
            marked.Add(AnalyzerConfig.Parse(Mark(lines, i), configs[i].Path));
        }

        _set = AnalyzerConfigSet.Create(marked);
    }

    /// <summary>
    /// Whether the file says, ahead of its first section, that no file above it applies.
    /// </summary>
    public static bool IsRoot(string text)
    {
        var preamble = new StringBuilder("[*]\n");

        foreach(var line in SourceText.From(text).Lines)
        {
            var content = line.ToString();

            if(TryReadSection(content, out _))
                break;

            preamble.Append(content).Append('\n');
        }

        var config = AnalyzerConfig.Parse(preamble.ToString(), PreambleConfig);
        var set = AnalyzerConfigSet.Create(new AnalyzerConfig[] { config });
        var options = set.GetOptionsForSourcePath(PreambleSource).AnalyzerOptions;

        return options.TryGetValue("root", out var root) && Is(root, "true");
    }

    /// <summary>
    /// The checks for a source file. All are off for a file that a "generated_code = true" line covers, whatever the
    /// other lines say. A check without a preference is off, whatever severity is set for it.
    /// </summary>
    /// <param name="absoluteSourcePath">The file's full path, spelled as the paths of the .editorconfig files are.</param>
    /// <exception cref="AnalysisNotReadyException">A line that decides a check has a value that cannot be read.</exception>
    public StyleOptions ForFile(string absoluteSourcePath)
    {
        var lines = LinesFor(absoluteSourcePath);

        // ahead of the preferences: nothing of a generated file is checked, so a misspelled value does not matter there
        if(IsMarkedGenerated(lines))
            return StyleOptions.AllOff;

        return new StyleOptions
        {
            MultipleBlankLines = MultipleBlankLines(lines),
            NamespaceDeclaration = NamespaceDeclaration(lines),
            UsingPlacement = UsingPlacement(lines),
            ModifierOrder = Modifiers(lines)
        };
    }

    /// <summary>
    /// As for the compiler, only a value that reads as true or false counts. Neither the file's name nor its text is
    /// looked at.
    /// </summary>
    private static bool IsMarkedGenerated(Dictionary<string, List<MarkedSetting>> lines)
    {
        var line = Last(lines, GeneratedKey);

        return line != null && bool.TryParse(line.Value, out var generated) && generated;
    }

    private StyleOption MultipleBlankLines(Dictionary<string, List<MarkedSetting>> lines)
    {
        var preference = PreferenceOf(lines, BlankLinesKey);

        if(preference == null)
            return null;

        if(!bool.TryParse(ValueOf(preference), out var allowed))
            throw Unreadable(preference);

        if(allowed)
            return null;

        return OptionOf(lines, preference, StylePreference.NoMultipleBlankLines, null);
    }

    private StyleOption NamespaceDeclaration(Dictionary<string, List<MarkedSetting>> lines)
    {
        var preference = PreferenceOf(lines, NamespaceKey);

        if(preference == null)
            return null;

        var value = ValueOf(preference);

        if(value.SequenceEqual("file_scoped"))
            return OptionOf(lines, preference, StylePreference.FileScopedNamespace, null);

        if(value.SequenceEqual("block_scoped"))
            return OptionOf(lines, preference, StylePreference.BlockScopedNamespace, null);

        throw Unreadable(preference);
    }

    private StyleOption UsingPlacement(Dictionary<string, List<MarkedSetting>> lines)
    {
        var preference = PreferenceOf(lines, UsingKey);

        if(preference == null)
            return null;

        var value = ValueOf(preference);

        if(value.SequenceEqual("outside_namespace"))
            return OptionOf(lines, preference, StylePreference.UsingsOutsideNamespace, null);

        if(value.SequenceEqual("inside_namespace"))
            return OptionOf(lines, preference, StylePreference.UsingsInsideNamespace, null);

        if(value.SequenceEqual("outside_namespace_ignoring_aliases"))
            return OptionOf(lines, preference, StylePreference.UsingsOutsideNamespaceIgnoringAliases, null);

        throw Unreadable(preference);
    }

    private StyleOption Modifiers(Dictionary<string, List<MarkedSetting>> lines)
    {
        var preference = PreferenceOf(lines, ModifiersKey);

        if(preference == null)
            return null;

        return OptionOf(lines, preference, StylePreference.ModifiersInOrder, OrderOf(preference));
    }

    private ModifierOrder OrderOf(StyleSetting preference)
    {
        var list = ValueOf(preference).ToString();

        if(_orders.TryGetValue(list, out var order))
            return order;

        order = ModifierOrder.Read(list);

        if(order == null)
            throw Unreadable(preference);

        _orders.Add(list, order);

        return order;
    }

    /// <summary>
    /// The line of a preference that applies, or null when there is none or it is unset.
    /// </summary>
    /// <exception cref="AnalysisNotReadyException">The word behind its colon is not a severity.</exception>
    private StyleSetting PreferenceOf(Dictionary<string, List<MarkedSetting>> lines, string key)
    {
        var line = Last(lines, key);

        if(!Sets(line))
            return null;

        var preference = Setting(line, key);
        var suffix = SuffixOf(preference);

        // the compiler reads the severity behind the colon in lower case only
        if(suffix != null && !IsSeverity(suffix, StringComparison.Ordinal))
            throw Unreadable(preference);

        return preference;
    }

    private static ReadOnlySpan<char> ValueOf(StyleSetting preference)
    {
        var value = preference.Value.AsSpan();
        var colon = value.IndexOf(':');

        return colon < 0 ? value : value.Slice(0, colon).Trim();
    }

    /// <summary>
    /// The word behind the preference's colon, or null without a colon.
    /// </summary>
    private static string SuffixOf(StyleSetting preference)
    {
        var value = preference.Value.AsSpan();
        var colon = value.IndexOf(':');

        return colon < 0 ? null : value.Slice(colon + 1).Trim().ToString();
    }

    /// <summary>
    /// The check with its severity, or null when that reports nothing.
    /// </summary>
    private StyleOption OptionOf(Dictionary<string, List<MarkedSetting>> lines, StyleSetting preference, StylePreference choice, ModifierOrder order)
    {
        var id = IdOf(choice);
        var suffix = SuffixOf(preference);

        // "none" behind the colon turns the check off, whatever else sets a severity
        if(string.CompareOrdinal(suffix, "none") == 0)
            return null;

        var line = SeverityLineOf(lines, id);
        var severity = line == null ? suffix : line.Value.ToLowerInvariant();

        // no severity, "none", "silent" and "refactoring" report nothing
        if(!IsReported(severity))
            return null;

        return new StyleOption
        {
            Id = id,
            Choice = choice,
            Order = order,
            HasVisibleSuffix = IsReported(suffix),
            Severity = severity,
            Preference = preference,
            SeveritySource = line == null ? preference : line
        };
    }

    private static string IdOf(StylePreference choice)
    {
        switch(choice)
        {
            case StylePreference.NoMultipleBlankLines:
                return BlankLinesId;
            case StylePreference.BlockScopedNamespace:
                return BlockNamespaceId;
            case StylePreference.FileScopedNamespace:
                return FileNamespaceId;
            case StylePreference.UsingsInsideNamespace:
            case StylePreference.UsingsOutsideNamespace:
            case StylePreference.UsingsOutsideNamespaceIgnoringAliases:
                return UsingId;
            case StylePreference.ModifiersInOrder:
                return ModifiersId;
            default:
                throw new ArgumentOutOfRangeException(nameof(choice), choice, null);
        }
    }

    /// <summary>
    /// The first of the rule's own line, the Style line and the line for all analyzers that sets a severity, or null
    /// when the severity is left to the preference.
    /// </summary>
    private StyleSetting SeverityLineOf(Dictionary<string, List<MarkedSetting>> lines, string id)
    {
        var key = SeverityKeyOf(id);
        var line = SetByLastSection(lines, key);

        if(!Sets(line))
        {
            key = CategoryKey;
            line = Last(lines, key);
        }

        if(!Sets(line))
        {
            key = GeneralKey;
            line = Last(lines, key);
        }

        // "default" ends the search
        if(!Sets(line) || Is(line.Value, "default"))
            return null;

        var setting = Setting(line, key);

        if(!IsSeverity(line.Value, StringComparison.OrdinalIgnoreCase))
            throw Unreadable(setting);

        return setting;
    }

    private static string SeverityKeyOf(string id)
    {
        return "dotnet_diagnostic." + id + ".severity";
    }

    private static bool Sets(MarkedSetting line)
    {
        return line != null && !Is(line.Value, Unset);
    }

    private static bool IsReported(string word)
    {
        return string.CompareOrdinal(word, "error") == 0
            || string.CompareOrdinal(word, "warning") == 0
            || string.CompareOrdinal(word, "suggestion") == 0;
    }

    /// <summary>
    /// The compiler skips an "unset" severity of a rule's own line, so an earlier section's severity stays. Within one
    /// section the last line is the one it sets.
    /// </summary>
    private static MarkedSetting SetByLastSection(Dictionary<string, List<MarkedSetting>> linesByKey, string key)
    {
        var held = (MarkedSetting)null;

        if(!linesByKey.TryGetValue(key, out var lines))
            return null;

        for(var i = 0; i < lines.Count; i++)
        {
            var next = i + 1;

            if(next < lines.Count && lines[next].Config == lines[i].Config && lines[next].HeaderLine == lines[i].HeaderLine)
                continue;

            if(Sets(lines[i]))
                held = lines[i];
        }

        return held;
    }

    private static MarkedSetting Last(Dictionary<string, List<MarkedSetting>> linesByKey, string key)
    {
        return linesByKey.TryGetValue(key, out var lines) ? lines[lines.Count - 1] : null;
    }

    /// <summary>
    /// The marked lines that apply to a source file, by their key, each list in the order the lines apply.
    /// </summary>
    private Dictionary<string, List<MarkedSetting>> LinesFor(string absoluteSourcePath)
    {
        var linesByKey = new Dictionary<string, List<MarkedSetting>>(StringComparer.OrdinalIgnoreCase);

        // a marked key reads cf.<file>.<header line>.<line>.<key>
        foreach(var pair in _set.GetOptionsForSourcePath(absoluteSourcePath).AnalyzerOptions)
        {
            var rest = pair.Key.AsSpan();

            if(!rest.StartsWith(Marker, StringComparison.Ordinal))
                continue;

            rest = rest.Slice(Marker.Length);

            if(!TryTakeNumber(ref rest, out var config) || !TryTakeNumber(ref rest, out var header) || !TryTakeNumber(ref rest, out var line))
                continue;

            var key = rest.ToString();

            if(!linesByKey.TryGetValue(key, out var lines))
            {
                lines = new List<MarkedSetting>();
                linesByKey.Add(key, lines);
            }

            lines.Add(new MarkedSetting(config, header, line, pair.Value));
        }

        foreach(var lines in linesByKey.Values)
        {
            lines.Sort(MarkedSetting.Order);
        }

        return linesByKey;
    }

    private static bool TryTakeNumber(ref ReadOnlySpan<char> rest, out int number)
    {
        number = 0;
        var dot = rest.IndexOf('.');

        if(dot < 0 || !int.TryParse(rest.Slice(0, dot), NumberStyles.None, CultureInfo.InvariantCulture, out number))
            return false;

        rest = rest.Slice(dot + 1);

        return true;
    }

    private static string Mark(TextLineCollection lines, int config)
    {
        var marked = new StringBuilder();
        var header = -1;

        for(var i = 0; i < lines.Count; i++)
        {
            var content = lines[i].ToString();
            var start = content.Length - content.AsSpan().TrimStart().Length;

            if(TryReadSection(content, out _))
            {
                header = i;
            }
            else if(header >= 0 && MayDecide(content.AsSpan(start)))
            {
                var mark = string.Create(CultureInfo.InvariantCulture, $"{Marker}{config}.{header}.{i}.");

                content = content.Insert(start, mark);
            }
            else if(header >= 0)
            {
                content = string.Empty;
            }

            marked.Append(content).Append('\n');
        }

        return marked.ToString();
    }

    /// <summary>
    /// Whether a line begins like one of the keys the checks read. The compiler's parser still reads its key and value.
    /// </summary>
    private static bool MayDecide(ReadOnlySpan<char> line)
    {
        foreach(var key in Keys)
        {
            if(line.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// A section header as the compiler's parser takes one: nothing but a comment may follow its closing bracket.
    /// </summary>
    private static bool TryReadSection(string content, out string name)
    {
        var line = content.AsSpan().Trim();
        var closing = -1;
        var end = 1;

        name = null;

        if(line.IsEmpty || line[0] != '[')
            return false;

        while(end < line.Length && ((line[end] != '#' && line[end] != ';') || line[end - 1] == '\\'))
        {
            if(line[end] == ']')
                closing = end;

            end++;
        }

        if(closing <= 1 || !line.Slice(closing + 1, end - closing - 1).IsWhiteSpace())
            return false;

        name = line.Slice(1, closing - 1).ToString();

        return true;
    }

    private static bool Is(string value, string word)
    {
        return string.Equals(value, word, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSeverity(string word, StringComparison comparison)
    {
        return string.Equals(word, "none", comparison)
            || string.Equals(word, "silent", comparison)
            || string.Equals(word, "refactoring", comparison)
            || string.Equals(word, "suggestion", comparison)
            || string.Equals(word, "warning", comparison)
            || string.Equals(word, "error", comparison);
    }

    private StyleSetting Setting(MarkedSetting line, string key)
    {
        TryReadSection(_lines[line.Config][line.HeaderLine].ToString(), out var section);

        return new StyleSetting { File = _configs[line.Config].Path, Section = section, Key = key, Value = line.Value, Line = line.Line + 1 };
    }

    private static AnalysisNotReadyException Unreadable(StyleSetting setting)
    {
        var message = string.Create(CultureInfo.InvariantCulture, $"{setting.File}, line {setting.Line}: the value of {setting.Key} cannot be read.");

        return new AnalysisNotReadyException(message);
    }
}