using System;
using CF.Core.Texts;
using Xunit;

namespace CF.Tests.Texts;

/// <summary>
/// The shared cutter of text gives the pieces, the lines and the count of a marker that the code used to find by hand.
/// </summary>
public sealed class TextPiecesTests
{
    private static readonly string[] _piecesWithEmptyOnes = new string[] { "a", string.Empty, "b", string.Empty };
    private static readonly string[] _oneEmptyPiece = new string[] { string.Empty };
    private static readonly string[] _piecesThatHoldText = new string[] { "a", "b" };
    private static readonly string[] _linesOfMixedEndings = new string[] { "first", "second", "a\rb", string.Empty };

    /// <summary>
    /// Every piece is kept, as string.Split keeps them: two separators side by side and a separator at the end each give
    /// an empty piece, and an empty text is one empty piece.
    /// </summary>
    [Fact]
    public void PiecesKeepTheEmptyOnes()
    {
        Assert.Equal(_piecesWithEmptyOnes, TextPieces.PiecesOf("a||b|", '|'));
        Assert.Equal(_oneEmptyPiece, TextPieces.PiecesOf(string.Empty, '|'));
    }

    /// <summary>
    /// The pieces that hold text leave the empty ones out, and an empty text has none.
    /// </summary>
    [Fact]
    public void NonEmptyPiecesLeaveTheEmptyOnesOut()
    {
        Assert.Equal(_piecesThatHoldText, TextPieces.NonEmptyPiecesOf("|a||b|", '|'));
        Assert.Empty(TextPieces.NonEmptyPiecesOf(string.Empty, '|'));
    }

    /// <summary>
    /// A line loses its ending whether it is a line feed or a carriage return and a line feed; a carriage return inside
    /// a line stays, and a text that ends with a line ending has an empty last line.
    /// </summary>
    [Fact]
    public void LinesLoseEitherLineEnding()
    {
        Assert.Equal(_linesOfMixedEndings, TextPieces.LinesOf("first\r\nsecond\na\rb\r\n"));
        Assert.Equal(_oneEmptyPiece, TextPieces.LinesOf(string.Empty));
    }

    /// <summary>
    /// Taking the next piece leaves what follows the separator, and the last piece leaves nothing.
    /// </summary>
    [Fact]
    public void TakingAPieceLeavesTheRest()
    {
        var remaining = "one two".AsSpan();
        var first = TextPieces.TakeNext(ref remaining, ' ').ToString();
        var rest = remaining.ToString();
        var second = TextPieces.TakeNext(ref remaining, ' ').ToString();

        Assert.Equal("one", first);
        Assert.Equal("two", rest);
        Assert.Equal("two", second);
        Assert.True(remaining.IsEmpty);
    }

    /// <summary>
    /// A marker is counted where it stands, without overlap, and an empty marker is refused.
    /// </summary>
    [Fact]
    public void CountsAMarkerWithoutOverlap()
    {
        Assert.Equal(2, TextPieces.CountOf("aaaa", "aa"));
        Assert.Equal(0, TextPieces.CountOf("abc", "x"));
        Assert.Equal(1, TextPieces.CountOf("\"suppressions\": []", "\"suppressions\""));
        Assert.Throws<ArgumentException>(CountAnEmptyMarker);
    }

    private static void CountAnEmptyMarker()
    {
        TextPieces.CountOf("abc", string.Empty);
    }
}