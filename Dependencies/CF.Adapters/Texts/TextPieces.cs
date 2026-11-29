using System;
using System.Collections.Generic;

namespace CF.Adapters.Texts;

/// <summary>
/// Cuts text into the pieces between a separator, as spans, so that a string is made only for a piece that is kept.
/// </summary>
internal static class TextPieces
{
    /// <summary>
    /// Takes the text up to the next separator off the front of what remains, and leaves the text after the separator.
    /// </summary>
    public static ReadOnlySpan<char> TakeNext(ref ReadOnlySpan<char> remaining, char separator)
    {
        var end = remaining.IndexOf(separator);

        if(end < 0)
        {
            var last = remaining;

            remaining = ReadOnlySpan<char>.Empty;

            return last;
        }

        var piece = remaining.Slice(0, end);

        remaining = remaining.Slice(end + 1);

        return piece;
    }

    /// <summary>
    /// The pieces of the text between the separator that are not empty, in order.
    /// </summary>
    public static List<string> NonEmptyPiecesOf(ReadOnlySpan<char> text, char separator)
    {
        var pieces = new List<string>();
        var remaining = text;

        while(remaining.Length > 0)
        {
            var piece = TakeNext(ref remaining, separator);

            if(piece.Length > 0)
                pieces.Add(piece.ToString());
        }

        return pieces;
    }
}