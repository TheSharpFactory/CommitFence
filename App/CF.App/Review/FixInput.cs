using System;
using System.IO;
using CF.Core.Fixes;
using CF.Core.Texts;

namespace CF.App.Review;

/// <summary>
/// Whether a fix was made from the text a finding was judged on. The places a fix leaves as they were are lines and columns of the
/// bytes it was made from, so they name the place of a finding only when those bytes hold the same lines as the reviewed text; the
/// line endings and the byte order mark may differ, as they do between the index and a working folder.
/// </summary>
internal static class FixInput
{
    private static char ByteOrderMark { get; } = '\uFEFF';

    public static bool IsReviewedText(Fix fix, string reviewed)
    {
        if(reviewed == null)
            return false;

        return SameLines(WithoutMark(TextOf(fix.Before)), WithoutMark(reviewed));
    }

    private static string TextOf(ReadOnlyMemory<byte> bytes)
    {
        using(var reader = new StreamReader(new MemoryStream(bytes.ToArray()), detectEncodingFromByteOrderMarks: true))
        {
            return reader.ReadToEnd();
        }
    }

    private static ReadOnlySpan<char> WithoutMark(string text)
    {
        var span = text.AsSpan();

        return span.Length > 0 && span[0] == ByteOrderMark ? span.Slice(1) : span;
    }

    private static bool SameLines(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
    {
        while(left.Length > 0 && right.Length > 0)
        {
            var leftLine = TextPieces.TakeNext(ref left, '\n').TrimEnd('\r');
            var rightLine = TextPieces.TakeNext(ref right, '\n').TrimEnd('\r');

            if(!leftLine.SequenceEqual(rightLine))
                return false;
        }

        return left.Length == 0 && right.Length == 0;
    }
}