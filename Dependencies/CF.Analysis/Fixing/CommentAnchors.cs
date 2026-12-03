using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Tells whether a comment stands between the same two tokens as it did: the nearest token before it and the nearest token after
/// it that the fix did not remove, which the fixed text must have on the same two sides of the comment, the tokens the fix added
/// not counting. A documentation comment may move from one place of its declaration to another: it stays when it is still on the
/// declaration it documented.
/// </summary>
internal sealed class CommentAnchors
{
    private readonly List<SyntaxToken> _before;
    private readonly List<SyntaxToken> _after;
    private readonly IReadOnlyList<int> _kept;
    private readonly bool[] _isKept;

    /// <param name="original">The syntax tree of the original text.</param>
    /// <param name="fixedTree">The syntax tree of the fixed text.</param>
    /// <param name="kept">Where each token of the original text stands in the fixed text, by the number of the token; -1 for a token that is gone. It has one entry for each token of the original text.</param>
    /// <exception cref="ArgumentException">The mapping has not one entry for each token of the original text.</exception>
    public CommentAnchors(SyntaxTree original, SyntaxTree fixedTree, IReadOnlyList<int> kept)
    {
        _before = TokensOf(original);

        if(kept.Count != _before.Count)
            throw new ArgumentException("The mapping of the kept tokens has " + kept.Count.ToString(CultureInfo.InvariantCulture) + " entries; the original text has " + _before.Count.ToString(CultureInfo.InvariantCulture) + " tokens.", nameof(kept));

        _after = TokensOf(fixedTree);
        _kept = kept;
        _isKept = new bool[_after.Count];

        foreach(var index in kept)
        {
            if(index >= 0 && index < _isKept.Length)
                _isKept[index] = true;
        }
    }

    private static List<SyntaxToken> TokensOf(SyntaxTree tree)
    {
        var tokens = new List<SyntaxToken>(tree.GetRoot().DescendantTokens());

        return tokens;
    }

    /// <summary>Whether the comment of the fixed text stands where the comment of the original stood.</summary>
    /// <param name="before">The comment of the original.</param>
    /// <param name="after">The comment of the fixed text that took its lines.</param>
    public bool Stays(CommentLines before, CommentLines after)
    {
        var position = before.Trivia.SpanStart;
        var movedPosition = after.Trivia.SpanStart;

        if(KeptBefore(position) == KeptBeforeIn(movedPosition) && NextKept(position) == NextKeptIn(movedPosition))
            return true;

        return IsOnTheSameDeclaration(before, after);
    }

    // The number, in the fixed text, of the nearest kept token before the position in the original text; -1 when there is none.
    private int KeptBefore(int position)
    {
        for(var i = _before.Count - 1; i >= 0; i--)
        {
            if(_before[i].Span.End <= position && _kept[i] >= 0)
                return _kept[i];
        }

        return -1;
    }

    // The number, in the fixed text, of the nearest kept token after the position in the original text.
    private int NextKept(int position)
    {
        for(var i = 0; i < _before.Count; i++)
        {
            if(_before[i].Span.End > position && _kept[i] >= 0)
                return _kept[i];
        }

        return _after.Count;
    }

    // The number of the nearest token before the position in the fixed text that comes from a token kept; -1 when there is none.
    // The tokens the fix added are passed over.
    private int KeptBeforeIn(int position)
    {
        for(var j = _after.Count - 1; j >= 0; j--)
        {
            if(_after[j].Span.End <= position && _isKept[j])
                return j;
        }

        return -1;
    }

    private int NextKeptIn(int position)
    {
        for(var i = 0; i < _after.Count; i++)
        {
            if(_after[i].Span.End > position && _isKept[i])
                return i;
        }

        return _after.Count;
    }

    // Both are documentation comments, and the declaration the first token after each belongs to is the same one.
    private bool IsOnTheSameDeclaration(CommentLines before, CommentLines after)
    {
        var declarationBefore = DeclarationOf(before);
        var declarationAfter = DeclarationOf(after);

        if(declarationBefore == null || declarationAfter == null)
            return false;

        for(var i = 0; i < _before.Count; i++)
        {
            if(_kept[i] >= 0 && declarationBefore.Span.Contains(_before[i].SpanStart))
                return declarationAfter.Span.Contains(_after[_kept[i]].SpanStart);
        }

        return false;
    }

    // The declaration a documentation comment stands in front of; nothing for any other comment.
    private static SyntaxNode DeclarationOf(CommentLines comment)
    {
        var isDocumentation = comment.Trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || comment.Trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);

        if(!isDocumentation)
            return null;

        for(var node = comment.Trivia.Token.Parent; node != null; node = node.Parent)
        {
            if(node is MemberDeclarationSyntax || node is EnumMemberDeclarationSyntax)
                return node;
        }

        return null;
    }
}