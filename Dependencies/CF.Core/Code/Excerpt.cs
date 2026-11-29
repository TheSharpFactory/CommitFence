using System;
using System.Collections.Generic;

namespace CF.Core.Code;

/// <summary>
/// Cuts the lines around one line out of a text: the way both faces show the code of a finding.
/// </summary>
public static class Excerpt
{
    /// <summary>
    /// The line and up to this many lines before it and after it, in order. Nothing when the text has no such line.
    /// </summary>
    /// <param name="content">The full source text.</param>
    /// <param name="line">The 1-based target line number.</param>
    /// <param name="linesAround">The number of context lines to include before and after <paramref name="line"/>.</param>
    /// <returns>The excerpt lines in ascending line order, or empty when <paramref name="line"/> is out of range.</returns>
    public static IReadOnlyList<ExcerptLine> Around(string content, int line, int linesAround)
    {
        return Around(content, LineStarts(content), line, linesAround);
    }

    /// <summary>
    /// The same cut, from the starts of the lines the text was split into once: many cuts of one text share one split.
    /// </summary>
    /// <param name="content">The full source text.</param>
    /// <param name="starts">The 0-based character offsets where each line begins.</param>
    /// <param name="line">The 1-based target line number.</param>
    /// <param name="linesAround">The number of context lines to include before and after <paramref name="line"/>.</param>
    /// <returns>The excerpt lines in ascending line order, or empty when <paramref name="line"/> is out of range.</returns>
    public static IReadOnlyList<ExcerptLine> Around(string content, IReadOnlyList<int> starts, int line, int linesAround)
    {
        if(line < 1 || line > starts.Count)
            return new List<ExcerptLine>();

        var first = Math.Max(1, line - linesAround);
        var last = Math.Min(starts.Count, line + linesAround);
        var lines = new List<ExcerptLine>();

        for(var number = first; number <= last; number++)
        {
            var start = starts[number - 1];
            var end = number < starts.Count ? starts[number] : content.Length;

            lines.Add(new ExcerptLine(number, start, TrimEnd(content, start, end)));
        }

        return lines;
    }

    /// <summary>
    /// Where each line of the text starts, in order; a text without a line break has one line.
    /// </summary>
    /// <param name="content">The full source text to index.</param>
    /// <returns>The 0-based starting character offsets of every line in <paramref name="content"/>.</returns>
    public static IReadOnlyList<int> LineStarts(string content)
    {
        var starts = new List<int> { 0 };

        for(var i = 0; i < content.Length; i++)
        {
            if(content[i] == '\n')
                starts.Add(i + 1);
        }

        return starts;
    }

    private static int TrimEnd(string content, int start, int end)
    {
        while(end > start && (content[end - 1] == '\n' || content[end - 1] == '\r'))
            end--;

        return end;
    }
}