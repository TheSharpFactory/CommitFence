using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The text of a piece of a declaration as the model keeps it: as it is written, or, when a comment or a directive sits
/// inside it, as its tokens one after the other, so that nothing but code goes into the text the model writes.
/// </summary>
internal static class SourceTexts
{
    /// <summary>The text of a node.</summary>
    /// <param name="node">The node.</param>
    public static string Of(SyntaxNode node)
    {
        return OfSpan(node, node.Span);
    }

    /// <summary>The text of a span inside a node.</summary>
    /// <param name="scope">The node that holds the span.</param>
    /// <param name="span">The span.</param>
    public static string OfSpan(SyntaxNode scope, TextSpan span)
    {
        if(HasNoise(scope, span))
            return TokensOf(scope, span);

        return scope.SyntaxTree.GetText().ToString(span).AsSpan().Trim().ToString();
    }

    /// <summary>Whether a comment of any kind sits inside the node.</summary>
    /// <param name="node">The node.</param>
    public static bool HasComment(SyntaxNode node)
    {
        foreach(var trivia in node.DescendantTrivia(node.Span))
        {
            if(IsComment(trivia))
                return true;
        }

        return false;
    }

    private static bool HasNoise(SyntaxNode scope, TextSpan span)
    {
        foreach(var trivia in scope.DescendantTrivia(span))
        {
            if(IsComment(trivia) || trivia.IsDirective)
                return true;
        }

        return false;
    }

    private static string TokensOf(SyntaxNode scope, TextSpan span)
    {
        var texts = new List<string>();

        foreach(var token in scope.DescendantTokens(span))
        {
            texts.Add(token.Text);
        }

        return string.Join(" ", texts);
    }

    /// <summary>Whether the trivia is a comment of any kind: a line, a block, or a documentation comment of either.</summary>
    /// <param name="trivia">The piece of white space around a token.</param>
    public static bool IsComment(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
    }
}