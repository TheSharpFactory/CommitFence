using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// One token of the head of a declaration, as the lexer reads it from a text: its kind and text, where it stands, and whether
/// a comment sits right before it or right after it.
/// </summary>
internal sealed class HeadToken
{
    /// <param name="token">The token the lexer read.</param>
    /// <param name="offset">Where the text the lexer read starts in the file; 0 for a text that is not in a file.</param>
    public HeadToken(SyntaxToken token, int offset)
    {
        RawKind = token.RawKind;
        Text = token.Text;
        Start = token.SpanStart + offset;
        End = token.Span.End + offset;
        HasCommentBefore = HasComment(token.LeadingTrivia);
        HasCommentAfter = HasComment(token.TrailingTrivia);
    }

    /// <summary>The kind of the token.</summary>
    public int RawKind { get; }

    /// <summary>The text of the token.</summary>
    public string Text { get; }

    /// <summary>Where the token starts in the file.</summary>
    public int Start { get; }

    /// <summary>Where the token ends in the file: the first character it does not hold.</summary>
    public int End { get; }

    /// <summary>True when a comment stands in the white space right before the token.</summary>
    public bool HasCommentBefore { get; }

    /// <summary>True when a comment stands in the white space right after the token, on its line.</summary>
    public bool HasCommentAfter { get; }

    /// <summary>Whether the other token has the same kind and the same text.</summary>
    /// <param name="other">The other token.</param>
    public bool IsSameAs(HeadToken other)
    {
        return RawKind == other.RawKind && string.CompareOrdinal(Text, other.Text) == 0;
    }

    private static bool HasComment(SyntaxTriviaList trivia)
    {
        foreach(var piece in trivia)
        {
            if(piece.IsKind(SyntaxKind.SingleLineCommentTrivia) || piece.IsKind(SyntaxKind.MultiLineCommentTrivia))
                return true;
        }

        return false;
    }
}