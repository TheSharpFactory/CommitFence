using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Fixing;

/// <summary>
/// The second proof: the tokens of the fixed text are the tokens of the original, in the same order, kind and text, except
/// the tokens the writers declared they add and remove; and every comment of the original is still there with the same text,
/// where a carriage return and line feed, a lone carriage return and a lone line feed are one and the same line ending.
/// </summary>
internal static class TokenProof
{
    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static string Check(ProofInput input)
    {
        var added = new List<string>();
        var removed = new List<string>();

        foreach(var place in input.Context.Taken)
        {
            added.AddRange(place.Write.Added);
            removed.AddRange(place.Write.Removed);
        }

        var tokens = CheckTokens(input, added, removed);

        if(tokens != null)
            return tokens;

        return CheckComments(input.Original.Tree, input.Fixed.Tree);
    }

    private static string CheckTokens(ProofInput input, List<string> added, List<string> removed)
    {
        var before = new List<SyntaxToken>(input.Original.Tree.GetRoot().DescendantTokens());
        var after = new List<SyntaxToken>(input.Fixed.Tree.GetRoot().DescendantTokens());
        var plainAdded = new List<string>(added);
        var plainRemoved = new List<string>(removed);
        var plain = new TokenAlignment
        {
            Before = before,
            After = after,
            Added = plainAdded,
            Removed = plainRemoved,
            Original = input.Original,
            LooksAhead = false
        };
        var failure = plain.Failure();

        if(failure == null)
            return null;

        // Where a token is declared both added and removed the plain way on can be the wrong one: it is tried again looking ahead.
        var lookingAdded = new List<string>(added);
        var lookingRemoved = new List<string>(removed);
        var looking = new TokenAlignment
        {
            Before = before,
            After = after,
            Added = lookingAdded,
            Removed = lookingRemoved,
            Original = input.Original,
            LooksAhead = true
        };

        if(looking.Failure() == null)
            return null;

        return failure;
    }

    private static string CheckComments(SyntaxTree original, SyntaxTree fixedTree)
    {
        var before = CommentsOf(original);
        var after = CommentsOf(fixedTree);
        var common = before.Count < after.Count ? before.Count : after.Count;

        for(var i = 0; i < common; i++)
        {
            if(!SameComment(before[i], after[i]))
                return RunReasons.CodeChanged("the comment " + RunReasons.Quoted(before[i]) + " was changed or moved");
        }

        if(before.Count > common)
            return RunReasons.CodeChanged("the comment " + RunReasons.Quoted(before[common]) + " is gone");

        if(after.Count > common)
            return RunReasons.CodeChanged("the fixed text has the comment " + RunReasons.Quoted(after[common]) + " that was not there");

        return null;
    }

    // Every character the same and in the same order, except that the three ways of ending a line count as one character; a
    // line ending in one comment has to stand where the other has a line ending too.
    private static bool SameComment(string before, string after)
    {
        var i = 0;
        var j = 0;

        while(i < before.Length && j < after.Length)
        {
            var left = LineEndingLength(before, i);
            var right = LineEndingLength(after, j);

            if(left > 0 || right > 0)
            {
                if(left == 0 || right == 0)
                    return false;

                i += left;
                j += right;

                continue;
            }

            if(before[i] != after[j])
                return false;

            i++;
            j++;
        }

        return i == before.Length && j == after.Length;
    }

    // How many characters the line ending at the position takes; none when no line ending starts there.
    private static int LineEndingLength(string text, int position)
    {
        if(text[position] == '\r' && position + 1 < text.Length && text[position + 1] == '\n')
            return 2;

        if(text[position] == '\r' || text[position] == '\n')
            return 1;

        return 0;
    }

    private static List<string> CommentsOf(SyntaxTree tree)
    {
        var comments = new List<string>();

        foreach(var trivia in tree.GetRoot().DescendantTrivia())
        {
            if(IsComment(trivia))
                comments.Add(trivia.ToString());
        }

        return comments;
    }

    private static bool IsComment(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
    }
}