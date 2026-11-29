using System;
using System.Collections.Generic;
using System.Linq;
using CF.App.Rules.Page.Code;
using CF.Core.Code;

namespace CF.App.Review;

/// <summary>
/// Cuts the lines around a finding out of the text of the file as the reviewed tree held it, coloured as Try it colours C#.
/// </summary>
internal static class CodeAround
{
    private static int LinesAround { get; } = 3;
    private static string Tab { get; } = "    ";

    /// <param name="content">The text of the file as the review read it.</param>
    /// <param name="line">The line of the finding.</param>
    /// <param name="isBlock">Whether the finding blocks.</param>
    /// <param name="diskNumber">The number each line has on the copy on disk, or nothing for a line that is no longer there; given
    /// only when the code was found on another line there and the box shows two number columns.</param>
    /// <param name="numberHead">The word over the first number column, which a screen reader says before the number.</param>
    public static IReadOnlyList<CodeLineViewModel> Cut(string content, int line, bool isBlock, Func<int, int?> diskNumber = null, string numberHead = "")
    {
        var cut = Excerpt.Around(content, line, LinesAround);

        if(cut.Count == 0)
            return new List<CodeLineViewModel>();

        var tokens = CSharpTokens.Scan(content);

        return cut.Select(excerpt => new CodeLineViewModel(excerpt.Number, Segments(content, excerpt.Start, excerpt.End, tokens), excerpt.Number == line, isBlock)
        {
            TwoNumbers = diskNumber != null,
            DiskNumber = diskNumber?.Invoke(excerpt.Number),
            NumberHead = numberHead
        }).ToList();
    }

    public static List<CodeSegment> Segments(string content, int start, int end, IReadOnlyList<CodeToken> tokens)
    {
        var segments = new List<CodeSegment>();
        var at = start;

        for(var index = FirstTokenAfter(tokens, start); index < tokens.Count && tokens[index].Start < end; index++)
        {
            var token = tokens[index];

            var from = Math.Max(token.Start, start);
            var to = Math.Min(token.End, end);

            if(from > at)
                segments.Add(new CodeSegment(content.Substring(at, from - at).Replace("\t", Tab, StringComparison.Ordinal), null));

            segments.Add(new CodeSegment(content.Substring(from, to - from).Replace("\t", Tab, StringComparison.Ordinal), TokenBrushNames.Of(token.Kind)));
            at = to;
        }

        if(at < end)
            segments.Add(new CodeSegment(content.Substring(at, end - at).Replace("\t", Tab, StringComparison.Ordinal), null));

        return segments;
    }

    private static int FirstTokenAfter(IReadOnlyList<CodeToken> tokens, int start)
    {
        var low = 0;
        var high = tokens.Count;

        while(low < high)
        {
            var middle = low + ((high - low) / 2);

            if(tokens[middle].End <= start)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }
}