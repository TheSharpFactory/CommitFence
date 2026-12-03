using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Fixing;

/// <summary>
/// Tells whether a change is made beside a directive: #region, #pragma, #endregion and the others.
/// </summary>
internal static class DirectiveGuard
{
    /// <summary>
    /// Whether any change touches a place where a directive stands: for each change, the trivia before every token of the
    /// span it changes, and the trivia before the token after that span. A change of no width is looked at the same way.
    /// A change that puts line endings in the place of as many line endings, and nothing else, is not looked at: it moves no
    /// directive and changes none.
    /// </summary>
    /// <param name="walk">The text the changes were made for.</param>
    /// <param name="edits">The changes.</param>
    public static bool IsBeside(FixWalk walk, IReadOnlyList<TextEdit> edits)
    {
        var root = walk.Tree.GetRoot();

        foreach(var edit in edits)
        {
            if(ReplacesLineEndings(walk.Text, edit))
                continue;

            var first = TokenAt(root, edit.Start);
            var last = TokenAt(root, edit.Length > 0 ? edit.End - 1 : edit.Start);

            if(HasDirectiveFrom(first, last) || HasDirective(last.GetNextToken(true).LeadingTrivia))
                return true;
        }

        return false;
    }

    // A directive stands before the first token, before the last, or before any token between them.
    private static bool HasDirectiveFrom(SyntaxToken first, SyntaxToken last)
    {
        var token = first;

        while(!token.IsKind(SyntaxKind.None))
        {
            if(HasDirective(token.LeadingTrivia))
                return true;

            if(token == last)
                return false;

            token = token.GetNextToken(true);
        }

        return false;
    }

    // The old text and the new text hold line endings and nothing else, as many of one as of the other.
    private static bool ReplacesLineEndings(string text, TextEdit edit)
    {
        var old = CountLineEndings(text.AsSpan(edit.Start, edit.Length));

        return old > 0 && old == CountLineEndings(edit.NewText.AsSpan());
    }

    // How many line endings the text holds when it holds nothing else; -1 when it holds another character.
    private static int CountLineEndings(ReadOnlySpan<char> text)
    {
        var count = 0;

        for(var i = 0; i < text.Length; i++)
        {
            if(text[i] != '\r' && text[i] != '\n')
                return -1;

            if(text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                i++;

            count++;
        }

        return count;
    }

    private static SyntaxToken TokenAt(SyntaxNode root, int position)
    {
        if(position >= root.FullSpan.End)
            return root.GetLastToken(true);

        return root.FindToken(position);
    }

    private static bool HasDirective(SyntaxTriviaList trivia)
    {
        foreach(var piece in trivia)
        {
            if(piece.IsDirective)
                return true;
        }

        return false;
    }
}