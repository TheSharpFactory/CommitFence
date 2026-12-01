using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// Tells whether a change is made beside a directive: #region, #pragma, #endregion and the others.
/// </summary>
internal static class DirectiveGuard
{
    /// <summary>
    /// Whether any change touches a place where a directive stands: for each change, the trivia before the first token of
    /// the span it changes, and the trivia before the token after that span. A change of no width is looked at the same way.
    /// </summary>
    /// <param name="walk">The text the changes were made for.</param>
    /// <param name="edits">The changes.</param>
    public static bool IsBeside(FixWalk walk, IReadOnlyList<TextEdit> edits)
    {
        var root = walk.Tree.GetRoot();

        foreach(var edit in edits)
        {
            var first = TokenAt(root, edit.Start);
            var last = TokenAt(root, edit.Length > 0 ? edit.End - 1 : edit.Start);
            var after = last.GetNextToken(true);

            if(HasDirective(first.LeadingTrivia) || HasDirective(after.LeadingTrivia))
                return true;
        }

        return false;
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