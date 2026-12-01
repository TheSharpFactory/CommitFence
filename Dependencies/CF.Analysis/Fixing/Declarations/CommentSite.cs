using System.Collections.Generic;
using CF.Analysis.Reader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Where the documentation comment of a declaration stands, as the reader of the code finds it: the comments right above its
/// first token, and the comments on the token after its last attribute list.
/// </summary>
internal sealed class CommentSite
{
    private CommentSite(IReadOnlyList<SyntaxTrivia> pieces, bool inTwoPieces)
    {
        Pieces = pieces;
        InTwoPieces = inTwoPieces;
    }

    /// <summary>The documentation comments, in the order written.</summary>
    public IReadOnlyList<SyntaxTrivia> Pieces { get; }

    /// <summary>True when there is a comment above the attributes and one below them.</summary>
    public bool InTwoPieces { get; }

    /// <summary>True when the declaration has no documentation comment.</summary>
    public bool IsEmpty
    {
        get
        {
            return Pieces.Count == 0;
        }
    }

    /// <summary>True when a comment is written between <c>/**</c> and <c>*/</c>.</summary>
    public bool HasBlock
    {
        get
        {
            foreach(var piece in Pieces)
            {
                if(piece.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
                    return true;
            }

            return false;
        }
    }

    /// <summary>Finds the documentation comments of the declaration.</summary>
    /// <param name="node">The syntax node of the declaration.</param>
    public static CommentSite Of(SyntaxNode node)
    {
        var member = (MemberDeclarationSyntax)node;
        var pieces = DeclarationFacts.DocumentationComments(member);
        var above = CountAbove(member);

        return new CommentSite(pieces, above > 0 && above < pieces.Count);
    }

    private static int CountAbove(MemberDeclarationSyntax member)
    {
        var count = 0;

        foreach(var trivia in member.GetLeadingTrivia())
        {
            if(trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
                count++;
        }

        return count;
    }
}