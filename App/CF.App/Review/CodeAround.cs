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

    /// <param name="request">The text of the file, the finding's line and how the numbers of the lines are shown.</param>
    public static IReadOnlyList<CodeLineViewModel> Cut(CodeCutRequest request)
    {
        var cut = Excerpt.Around(request.Content, request.Line, LinesAround);

        if(cut.Count == 0)
            return new List<CodeLineViewModel>();

        var tokens = CSharpTokens.Scan(request.Content);

        return cut.Select(excerpt => new CodeLineViewModel(excerpt.Number, Segments(request.Content, excerpt.Start, excerpt.End, tokens), excerpt.Number == request.Line, request.IsBlock)
        {
            TwoNumbers = request.DiskNumber != null,
            DiskNumber = request.DiskNumber?.Invoke(excerpt.Number),
            NumberHead = request.NumberHead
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