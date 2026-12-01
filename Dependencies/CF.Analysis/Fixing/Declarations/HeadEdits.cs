using System.Collections.Generic;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Places a change of the head in the text of the file by the span of the tokens it pairs with, and nowhere else: the text of
/// the person stays as it is, with its comments, spaces, tabs and line endings.
/// </summary>
internal static class HeadEdits
{
    /// <summary>The change to the text the change makes, or nothing and the reason it cannot be placed.</summary>
    /// <param name="found">The tokens of the head in the file; the change counts its tokens among these.</param>
    /// <param name="layout">How the file is laid out.</param>
    /// <param name="change">What changes in the head.</param>
    /// <param name="reason">The reason the change cannot be placed; nothing when it was placed.</param>
    public static TextEdit Of(IReadOnlyList<HeadToken> found, FileLayout layout, HeadChange change, out string reason)
    {
        reason = null;

        if(change.RemovedCount == 0)
            return Insertion(found, change, out reason);

        var first = found[change.Start];
        var last = found[change.Start + change.RemovedCount - 1];

        if(HasCommentBetween(found, change.Start, change.RemovedCount))
        {
            reason = DeclarationReasons.CommentBetweenModifiers();

            return null;
        }

        if(change.Added.Count > 0)
            return new TextEdit(first.Start, last.End - first.Start, TextOf(change.Added));

        return Removal(found, layout, change);
    }

    // New tokens go right before the token of the file the next token of the writer is paired with, followed by one space. The
    // change spans that token and writes it again as it is, so that a position at the start of the token follows the new text
    // and not the old: the proof that reads the place again finds the declaration where it starts.
    private static TextEdit Insertion(IReadOnlyList<HeadToken> found, HeadChange change, out string reason)
    {
        reason = null;

        if(change.Start >= found.Count)
        {
            reason = DeclarationReasons.NoPlaceForNewTokens();

            return null;
        }

        var paired = found[change.Start];

        return new TextEdit(paired.Start, paired.End - paired.Start, TextOf(change.Added) + " " + paired.Text);
    }

    // A token goes with the spaces and tabs after it on its line; alone on its line, the whole line goes with its line ending.
    private static TextEdit Removal(IReadOnlyList<HeadToken> found, FileLayout layout, HeadChange change)
    {
        var first = found[change.Start];
        var last = found[change.Start + change.RemovedCount - 1];
        var firstLine = layout.LineOf(first.Start);
        var lastLine = layout.LineOf(last.End - 1);
        var afterBlanks = layout.ForwardOverBlanks(last.End, lastLine.End);

        if(!layout.IsBlank(firstLine.Start, first.Start) || afterBlanks != lastLine.End)
            return new TextEdit(first.Start, afterBlanks - first.Start, string.Empty);

        if(change.Start == 0 && StartsNextLineTheSameWay(found, layout, change))
            return new TextEdit(first.Start, found[change.RemovedCount].Start - first.Start, string.Empty);

        return new TextEdit(firstLine.Start, lastLine.EndIncludingLineBreak - firstLine.Start, string.Empty);
    }

    // The keyword that goes is the first token of the declaration, alone on its line, and the next token starts the next line with
    // the same indentation. The line then goes as the same text does when it is taken from the keyword to the next token, and
    // the declaration starts, after the change, where it started before: the proof that reads the place again finds it there.
    private static bool StartsNextLineTheSameWay(IReadOnlyList<HeadToken> found, FileLayout layout, HeadChange change)
    {
        var last = found[change.RemovedCount - 1];

        if(change.RemovedCount >= found.Count)
            return false;

        var next = found[change.RemovedCount];
        var lastLine = layout.LineOf(last.End - 1);
        var nextLine = layout.LineOf(next.Start);

        if(nextLine.LineNumber != lastLine.LineNumber + 1 || !layout.IsBlank(nextLine.Start, next.Start))
            return false;

        if(last.HasCommentAfter || next.HasCommentBefore)
            return false;

        return string.CompareOrdinal(layout.IndentOf(found[0].Start), layout.IndentOf(next.Start)) == 0;
    }

    private static bool HasCommentBetween(IReadOnlyList<HeadToken> found, int start, int count)
    {
        for(var i = start; i < start + count - 1; i++)
        {
            if(found[i].HasCommentAfter || found[i + 1].HasCommentBefore)
                return true;
        }

        return false;
    }

    private static string TextOf(IReadOnlyList<HeadToken> tokens)
    {
        var texts = new List<string>();

        foreach(var token in tokens)
        {
            texts.Add(token.Text);
        }

        return string.Join(" ", texts);
    }
}