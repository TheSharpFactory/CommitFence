using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Marks the section lines of an .editorconfig file with where they stand, and reads the marks back from what the
/// compiler's parser gives for a source file.
/// </summary>
internal static class EditorConfigLines
{
    private static string Marker { get; } = "cf.";

    /// <summary>
    /// The file's text with a mark in front of each section line that begins like one of the keys. The other section
    /// lines are left empty, so every line keeps its number.
    /// </summary>
    /// <param name="lines">The lines of the file.</param>
    /// <param name="config">The place of the file in the chain, from 0 for the outermost.</param>
    /// <param name="keys">The keys that can decide a check, or how they begin.</param>
    public static string Mark(TextLineCollection lines, int config, string[] keys)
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
            else if(header >= 0 && MayDecide(content.AsSpan(start), keys))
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
    /// The marked lines that apply to a source file, by their key, each list in the order the lines apply.
    /// </summary>
    public static Dictionary<string, List<MarkedSetting>> LinesFor(AnalyzerConfigSet set, string absoluteSourcePath)
    {
        var linesByKey = new Dictionary<string, List<MarkedSetting>>(StringComparer.OrdinalIgnoreCase);

        // a marked key reads cf.<file>.<header line>.<line>.<key>
        foreach(var pair in set.GetOptionsForSourcePath(absoluteSourcePath).AnalyzerOptions)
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

    /// <summary>
    /// A section header as the compiler's parser takes one: nothing but a comment may follow its closing bracket.
    /// </summary>
    public static bool TryReadSection(string content, out string name)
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

    private static bool TryTakeNumber(ref ReadOnlySpan<char> rest, out int number)
    {
        number = 0;
        var dot = rest.IndexOf('.');

        if(dot < 0 || !int.TryParse(rest.Slice(0, dot), NumberStyles.None, CultureInfo.InvariantCulture, out number))
            return false;

        rest = rest.Slice(dot + 1);

        return true;
    }

    /// <summary>
    /// Whether a line begins like one of the keys the checks read. The compiler's parser still reads its key and value.
    /// </summary>
    private static bool MayDecide(ReadOnlySpan<char> line, string[] keys)
    {
        foreach(var key in keys)
        {
            if(line.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}