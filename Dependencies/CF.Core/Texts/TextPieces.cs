using System;
using System.Collections.Generic;

namespace CF.Core.Texts;

/// <summary>
/// Cuts text into the pieces between a separator, as spans, so that a string is made only for a piece that is kept.
/// </summary>
public static class TextPieces
{
    /// <summary>
    /// Takes the text up to the next separator off the front of what remains, and leaves the text after the separator.
    /// </summary>
    /// <param name="remaining">The text not yet taken; after the call, what follows the separator, or nothing when there was none.</param>
    /// <param name="separator">The character that ends a piece.</param>
    /// <returns>The piece before the separator, or all that remained when there was no separator.</returns>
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
    /// <param name="text">The text to cut.</param>
    /// <param name="separator">The character between two pieces.</param>
    /// <returns>The pieces that hold at least one character.</returns>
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

    /// <summary>
    /// Every piece of the text between the separator, in order, the empty ones too: a text with two separators has three
    /// pieces, and an empty text has one empty piece.
    /// </summary>
    /// <param name="text">The text to cut.</param>
    /// <param name="separator">The character between two pieces.</param>
    /// <returns>One piece more than the text has separators.</returns>
    public static List<string> PiecesOf(ReadOnlySpan<char> text, char separator)
    {
        var pieces = new List<string>();
        var remaining = text;
        var end = remaining.IndexOf(separator);

        while(end >= 0)
        {
            pieces.Add(remaining.Slice(0, end).ToString());
            remaining = remaining.Slice(end + 1);
            end = remaining.IndexOf(separator);
        }

        pieces.Add(remaining.ToString());

        return pieces;
    }

    /// <summary>
    /// The lines of the text without their line endings, whether a line ends with a line feed alone or with a carriage
    /// return before it. A text that ends with a line ending has an empty last line.
    /// </summary>
    /// <param name="text">The text to cut into lines.</param>
    /// <returns>One line more than the text has line feeds.</returns>
    public static List<string> LinesOf(ReadOnlySpan<char> text)
    {
        var lines = new List<string>();
        var remaining = text;
        var end = remaining.IndexOf('\n');

        while(end >= 0)
        {
            lines.Add(WithoutCarriageReturn(remaining.Slice(0, end)).ToString());
            remaining = remaining.Slice(end + 1);
            end = remaining.IndexOf('\n');
        }

        lines.Add(remaining.ToString());

        return lines;
    }

    /// <summary>
    /// How many times the marker stands in the text, counted from the start without overlap and compared character by
    /// character.
    /// </summary>
    /// <param name="text">The text to look in.</param>
    /// <param name="marker">The text to count; it holds at least one character.</param>
    /// <returns>The number of places where the marker stands.</returns>
    /// <exception cref="ArgumentException">The marker is empty.</exception>
    public static int CountOf(ReadOnlySpan<char> text, ReadOnlySpan<char> marker)
    {
        if(marker.Length == 0)
            throw new ArgumentException("The text to count is empty.", nameof(marker));

        var count = 0;
        var remaining = text;
        var at = remaining.IndexOf(marker, StringComparison.Ordinal);

        while(at >= 0)
        {
            count++;
            remaining = remaining.Slice(at + marker.Length);
            at = remaining.IndexOf(marker, StringComparison.Ordinal);
        }

        return count;
    }

    private static ReadOnlySpan<char> WithoutCarriageReturn(ReadOnlySpan<char> line)
    {
        if(line.Length > 0 && line[line.Length - 1] == '\r')
            return line.Slice(0, line.Length - 1);

        return line;
    }
}