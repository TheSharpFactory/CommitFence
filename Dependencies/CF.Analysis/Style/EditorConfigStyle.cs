using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Reads what a chain of .editorconfig files says about a style check for a source file, the way the SDK's analyzer
/// reads it. Nothing is read from disk.
/// </summary>
/// <remarks>
/// The compiler's parser does not tell where a value came from. So each section line whose key can decide the check is
/// given to it with a mark in front of that key, which names the file, the section and the line: the compiler's section
/// matching then hands back each line that applies, not just the last one. The other section lines are left out. The
/// caller gives the files of one folder's chain, outermost first, none from above the repository's folder. A file that
/// says root = true discards the ones before it.
/// </remarks>
internal sealed class EditorConfigStyle
{
    private static string Marker { get; } = "cf.";
    private static string BlankLinesKey { get; } = "dotnet_style_allow_multiple_blank_lines_experimental";
    private static string BlankLinesIdKey { get; } = "dotnet_diagnostic.IDE2000.severity";
    private static string CategoryKey { get; } = "dotnet_analyzer_diagnostic.category-Style.severity";
    private static string GeneralKey { get; } = "dotnet_analyzer_diagnostic.severity";
    private static string GeneratedKey { get; } = "generated_code";
    private static string PreambleConfig { get; } = "/preamble/.editorconfig";
    private static string PreambleSource { get; } = "/preamble/source.cs";
    private static string Unset { get; } = "unset";

    private readonly IReadOnlyList<ProjectFileText> _configs;
    private readonly List<TextLineCollection> _lines = new List<TextLineCollection>();
    private readonly AnalyzerConfigSet _set;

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
    /// The IDE2000 check for a source file, or null when it is off. It is off for a file that a "generated_code = true"
    /// line covers, whatever the other lines say.
    /// </summary>
    /// <param name="absoluteSourcePath">The file's full path, spelled as the paths of the .editorconfig files are.</param>
    /// <exception cref="AnalysisNotReadyException">A line that decides the check has a value that cannot be read.</exception>
    public StyleOption MultipleBlankLinesFor(string absoluteSourcePath)
    {
        var options = _set.GetOptionsForSourcePath(absoluteSourcePath).AnalyzerOptions;

        // ahead of the preference: nothing of a generated file is checked, so a misspelled value does not matter there
        if(IsMarkedGenerated(options))
            return null;

        var preference = Last(LinesOf(options, BlankLinesKey));

        if(preference == null || Is(preference.Value, Unset))
            return null;

        var colon = preference.Value.AsSpan().IndexOf(':');
        var flagLength = colon < 0 ? preference.Value.Length : colon;

        if(!bool.TryParse(preference.Value.AsSpan(0, flagLength).Trim(), out var allowed))
            throw Unreadable(preference, BlankLinesKey);

        var inline = (string)null;

        // the compiler reads the severity behind the colon in lower case only
        if(colon >= 0)
        {
            inline = preference.Value.AsSpan(colon + 1).Trim().ToString();

            if(!IsSeverity(inline, StringComparison.Ordinal))
                throw Unreadable(preference, BlankLinesKey);
        }

        // "none" behind the colon turns the check off, whatever else sets a severity
        if(allowed || string.CompareOrdinal(inline, "none") == 0)
            return null;

        return WithSeverity(options, Setting(preference, BlankLinesKey), inline);
    }

    /// <summary>
    /// As for the compiler, only a value that reads as true or false counts. Neither the file's name nor its text is
    /// looked at.
    /// </summary>
    private static bool IsMarkedGenerated(ImmutableDictionary<string, string> options)
    {
        var line = Last(LinesOf(options, GeneratedKey));

        return line != null && bool.TryParse(line.Value, out var generated) && generated;
    }

    /// <summary>
    /// The first of the rule's own line, the Style line and the line for all analyzers that sets a severity decides;
    /// without one, the severity behind the preference's colon does.
    /// </summary>
    private StyleOption WithSeverity(ImmutableDictionary<string, string> options, StyleSetting preference, string inline)
    {
        var key = BlankLinesIdKey;
        var line = SetByLastSection(LinesOf(options, key));

        if(!Sets(line))
        {
            key = CategoryKey;
            line = Last(LinesOf(options, key));
        }

        if(!Sets(line))
        {
            key = GeneralKey;
            line = Last(LinesOf(options, key));
        }

        var word = inline;
        var source = preference;

        // "default" ends the search and leaves the severity to the preference
        if(Sets(line) && !Is(line.Value, "default"))
        {
            if(!IsSeverity(line.Value, StringComparison.OrdinalIgnoreCase))
                throw Unreadable(line, key);

            word = line.Value.ToLowerInvariant();
            source = Setting(line, key);
        }

        // no severity, "none", "silent" and "refactoring" report nothing
        if(!IsReported(word))
            return null;

        return new StyleOption { Severity = word, Preference = preference, SeveritySource = source };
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
    private static MarkedSetting SetByLastSection(List<MarkedSetting> lines)
    {
        var held = (MarkedSetting)null;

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

    private static MarkedSetting Last(List<MarkedSetting> lines)
    {
        if(lines.Count == 0)
            return null;

        return lines[lines.Count - 1];
    }

    private static List<MarkedSetting> LinesOf(ImmutableDictionary<string, string> options, string key)
    {
        var lines = new List<MarkedSetting>();

        // a marked key reads cf.<file>.<header line>.<line>.<key>
        foreach(var pair in options)
        {
            var rest = pair.Key.AsSpan();

            if(!rest.StartsWith(Marker, StringComparison.Ordinal))
                continue;

            rest = rest.Slice(Marker.Length);

            if(!TryTakeNumber(ref rest, out var config) || !TryTakeNumber(ref rest, out var header) || !TryTakeNumber(ref rest, out var line))
                continue;

            if(rest.Equals(key, StringComparison.OrdinalIgnoreCase))
                lines.Add(new MarkedSetting(config, header, line, pair.Value));
        }

        lines.Sort(MarkedSetting.Order);

        return lines;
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
    /// Whether a line begins like one of the keys this check reads. The compiler's parser still reads its key and value.
    /// </summary>
    private static bool MayDecide(ReadOnlySpan<char> line)
    {
        return line.StartsWith(BlankLinesKey, StringComparison.OrdinalIgnoreCase)
            || line.StartsWith(BlankLinesIdKey, StringComparison.OrdinalIgnoreCase)
            || line.StartsWith(CategoryKey, StringComparison.OrdinalIgnoreCase)
            || line.StartsWith(GeneralKey, StringComparison.OrdinalIgnoreCase)
            || line.StartsWith(GeneratedKey, StringComparison.OrdinalIgnoreCase);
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

    private AnalysisNotReadyException Unreadable(MarkedSetting line, string key)
    {
        var message = string.Create(CultureInfo.InvariantCulture, $"{_configs[line.Config].Path}, line {line.Line + 1}: the value of {key} cannot be read.");

        return new AnalysisNotReadyException(message);
    }
}