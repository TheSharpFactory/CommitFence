using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// The second proof: the tokens of the fixed text are the tokens of the original, in the same order, kind and text, except
/// the tokens the writers declared they add and remove, each as many times as declared; and the comments are those of the
/// original, in the same places, but for the lines of comment the writers declared they add (<see cref="CommentProof" />).
/// </summary>
internal static class TokenProof
{
    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static string Check(ProofInput input)
    {
        var added = new List<string>();
        var removed = new List<string>();
        var commentLines = new List<string>();

        foreach(var place in input.Context.Taken)
        {
            added.AddRange(place.Write.Added);
            removed.AddRange(place.Write.Removed);
            commentLines.AddRange(place.Write.CommentLines);
        }

        var tokens = CheckTokens(input, added, removed, out var kept);

        if(tokens != null)
            return tokens;

        return CommentProof.Check(input.Original.Tree, input.Fixed.Tree, commentLines, kept);
    }

    // The reason the tokens do not line up, or nothing when they do, and then where each token of the original text stands in the
    // fixed text.
    private static string CheckTokens(ProofInput input, List<string> added, List<string> removed, out List<int> kept)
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

        kept = plain.Kept;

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
        {
            kept = looking.Kept;

            return null;
        }

        var search = new TokenSearch
        {
            Before = before,
            After = after,
            Added = added,
            Removed = removed
        };

        if(search.Aligns())
        {
            kept = search.Kept;

            return null;
        }

        return failure;
    }
}