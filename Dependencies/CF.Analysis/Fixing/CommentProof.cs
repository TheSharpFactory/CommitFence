using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Fixing;

/// <summary>
/// The proof of the comments: the comments of the fixed text, with exactly the lines the writers declared they add taken out,
/// each declared line once where it stands, are the comments of the original in the same order, every other character the
/// same, a comment on the line of a directive among them. A carriage return and line feed, a lone carriage return and a lone line
/// feed are one and the same line ending. Each comment of the original also stands between the same two tokens, the nearest ones
/// the fix did not remove, as before, but for a documentation comment that stays on the declaration it documents.
/// </summary>
internal static class CommentProof
{
    private static string Blanks { get; } = " \t";

    /// <summary>The reason the comments of the fixed text do not pass, or nothing when they do.</summary>
    /// <param name="original">The syntax tree of the original text.</param>
    /// <param name="fixedTree">The syntax tree of the fixed text.</param>
    /// <param name="declared">The lines of comment the writers declared they add, each without its indentation.</param>
    /// <param name="kept">Where each token of the original text stands in the fixed text, by the number of the token; -1 for a token that is gone.</param>
    public static string Check(SyntaxTree original, SyntaxTree fixedTree, IReadOnlyList<string> declared, IReadOnlyList<int> kept)
    {
        var before = CommentsOf(original);
        var after = CommentsOf(fixedTree);
        var pending = Trimmed(declared);
        var walk = new CommentWalk(before);

        foreach(var comment in after)
        {
            var reason = CheckComment(walk, comment, pending);

            if(reason != null)
                return reason;
        }

        if(walk.Current < walk.Count)
            return RunReasons.CodeChanged("the comment " + RunReasons.Quoted(walk.CurrentComment().Text) + " is gone");

        if(pending.Count > 0)
            return RunReasons.CodeChanged("a line of comment a writer declared was not found: " + RunReasons.Quoted(pending[0]));

        return CheckPlaces(original, fixedTree, walk, kept);
    }

    // Each comment of the original stands between the same tokens that were kept as before.
    private static string CheckPlaces(SyntaxTree original, SyntaxTree fixedTree, CommentWalk walk, IReadOnlyList<int> kept)
    {
        var anchors = new CommentAnchors(original, fixedTree, kept);

        for(var i = 0; i < walk.Count; i++)
        {
            var claimant = walk.ClaimedBy(i);

            if(claimant != null && !anchors.Stays(walk.CommentAt(i), claimant))
                return Changed(walk.CommentAt(i));
        }

        return null;
    }

    // The lines of one comment of the fixed text are either the lines of the next comment of the original, with declared lines
    // among them, or all declared lines of a comment that is new. A new comment may start with the very lines the next comment of
    // the original starts with, so when the first reading fails the second is tried.
    private static string CheckComment(CommentWalk walk, CommentLines comment, List<string> pending)
    {
        var current = walk.Current;
        var line = walk.Line;
        var spare = new List<string>(pending);
        var failure = Claim(walk, comment, pending);

        if(failure == null)
        {
            if(walk.Current > current)
                walk.NoteClaim(current, comment);

            return null;
        }

        walk.Return(current, line);
        pending.Clear();
        pending.AddRange(spare);

        if(AllDeclared(comment, pending))
            return null;

        pending.Clear();
        pending.AddRange(spare);

        return failure;
    }

    private static bool AllDeclared(CommentLines comment, List<string> pending)
    {
        foreach(var line in comment.Lines)
        {
            if(!TakeOut(pending, line))
                return false;
        }

        return true;
    }

    private static string Claim(CommentWalk walk, CommentLines comment, List<string> pending)
    {
        var claimed = false;

        for(var i = 0; i < comment.Lines.Count; i++)
        {
            if(walk.TakesNext(comment.Lines[i], i == 0))
            {
                claimed = true;

                continue;
            }

            if(TakeOut(pending, comment.Lines[i]))
                continue;

            return Unmatched(walk, comment, claimed);
        }

        if(!claimed)
            return null;

        if(!walk.CurrentIsDone())
            return Changed(walk.CurrentComment());

        walk.Next();

        return null;
    }

    private static string Unmatched(CommentWalk walk, CommentLines comment, bool claimed)
    {
        if(claimed || walk.Current < walk.Count)
            return Changed(walk.CurrentComment());

        return RunReasons.CodeChanged("the fixed text has the comment " + RunReasons.Quoted(comment.Text) + " that was not there");
    }

    private static string Changed(CommentLines comment)
    {
        return RunReasons.CodeChanged("the comment " + RunReasons.Quoted(comment.Text) + " was changed or moved");
    }

    // One declared line with this text, taken out; false when none is left.
    private static bool TakeOut(List<string> pending, string line)
    {
        var text = line.AsSpan().Trim(Blanks);

        for(var i = 0; i < pending.Count; i++)
        {
            if(text.SequenceEqual(pending[i].AsSpan()))
            {
                pending.RemoveAt(i);

                return true;
            }
        }

        return false;
    }

    private static List<string> Trimmed(IReadOnlyList<string> declared)
    {
        var lines = new List<string>();

        foreach(var line in declared)
        {
            lines.Add(line.AsSpan().Trim(Blanks).ToString());
        }

        return lines;
    }

    private static List<CommentLines> CommentsOf(SyntaxTree tree)
    {
        var comments = new List<CommentLines>();

        foreach(var trivia in tree.GetRoot().DescendantTrivia())
        {
            Collect(trivia, comments);
        }

        return comments;
    }

    // A comment, or the comment that sits on the line of a directive, inside the directive.
    private static void Collect(SyntaxTrivia trivia, List<CommentLines> comments)
    {
        if(IsComment(trivia))
        {
            comments.Add(new CommentLines(trivia));

            return;
        }

        if(!trivia.IsDirective || !trivia.HasStructure)
            return;

        foreach(var inner in trivia.GetStructure().DescendantTrivia())
        {
            Collect(inner, comments);
        }
    }

    private static bool IsComment(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
    }
}