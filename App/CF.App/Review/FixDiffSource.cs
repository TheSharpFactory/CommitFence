using System;
using System.Collections.Generic;
using System.IO;
using CF.App.Rules.Page.Code;
using CF.Core.Code;

namespace CF.App.Review;

/// <summary>One version of the source file, with token and line positions for drawing diff rows.</summary>
internal sealed class FixDiffSource
{
    private readonly string _text;
    private readonly IReadOnlyList<int> _starts;
    private readonly IReadOnlyList<CodeToken> _tokens;

    public FixDiffSource(ReadOnlyMemory<byte> bytes)
    {
        using(var input = new MemoryStream(bytes.ToArray()))
        {
            using(var reader = new StreamReader(input))
            {
                _text = reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
                _starts = Excerpt.LineStarts(_text);
                _tokens = CSharpTokens.Scan(_text);
            }
        }
    }

    public FixDiffLine Row(int? oldLine, int? newLine)
    {
        var number = newLine.HasValue ? newLine.Value : oldLine.Value;
        var excerpt = Excerpt.Around(_text, _starts, number, 0);
        var segments = excerpt.Count > 0 ? CodeAround.Segments(_text, excerpt[0].Start, excerpt[0].End, _tokens) : new List<CodeSegment>();

        return new FixDiffLine(oldLine, newLine, segments);
    }
}