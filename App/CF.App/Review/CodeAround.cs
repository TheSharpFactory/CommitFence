using System;
using System.Collections.Generic;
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

        var lines = new List<CodeLineViewModel>(cut.Count);

        foreach(var excerpt in cut)
        {
            var segments = Segments(request.Content, excerpt.Start, excerpt.End, tokens);
            var diskNumber = request.DiskNumber;

            lines.Add(new CodeLineViewModel(excerpt.Number, segments, excerpt.Number == request.Line, request.IsBlock)
            {
                TwoNumbers = diskNumber != null,
                DiskNumber = diskNumber == null ? null : diskNumber(excerpt.Number),
                NumberHead = request.NumberHead
            });
        }

        return lines;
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
                segments.Add(new CodeSegment(content.AsSpan().Slice(at, from - at).ToString().Replace("\t", Tab, StringComparison.Ordinal), null));

            segments.Add(new CodeSegment(content.AsSpan().Slice(from, to - from).ToString().Replace("\t", Tab, StringComparison.Ordinal), TokenBrushNames.Of(token.Kind)));
            at = to;
        }

        if(at < end)
            segments.Add(new CodeSegment(content.AsSpan().Slice(at, end - at).ToString().Replace("\t", Tab, StringComparison.Ordinal), null));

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