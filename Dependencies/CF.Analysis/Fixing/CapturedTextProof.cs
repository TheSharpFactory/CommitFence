using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// The proof of the text a called method receives: no change of the run, by any writer or plain form, changes the text of an
/// expression that a called method receives through a parameter marked CallerArgumentExpression, since that text is part of what
/// the program gets. Each change is read where it stands in the original text, and the compiler is asked of a call only when a
/// change lies inside an expression the call passes. The proof names the places whose changes it refuses.
/// </summary>
internal static class CapturedTextProof
{
    /// <summary>The places taken whose changes would change a text a called method receives, each with its reason.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static NotFixedPlaces Refused(ProofInput input)
    {
        var refused = new NotFixedPlaces();

        foreach(var place in input.Context.Taken)
        {
            if(ChangesKeptText(input, place))
                refused.Note(place.Key, RunReasons.TextIsKept());
        }

        return refused;
    }

    private static bool ChangesKeptText(ProofInput input, TakenPlace place)
    {
        var root = input.Original.Tree.GetRoot();

        foreach(var edit in place.Write.Edits)
        {
            var change = input.Context.Trail.InOriginal(edit, place.Pass);

            foreach(var token in TokensAt(root, change))
            {
                if(IsInsideKeptText(input.Original.Model, token, change))
                    return true;
            }
        }

        return false;
    }

    // The tokens a change can reach: the one where it starts, the one just before it, and the one where it ends.
    private static List<SyntaxToken> TokensAt(SyntaxNode root, TextEdit change)
    {
        var tokens = new List<SyntaxToken>();

        AddTokenAt(tokens, root, change.Start);

        if(change.Start > 0)
            AddTokenAt(tokens, root, change.Start - 1);

        if(change.End > change.Start)
            AddTokenAt(tokens, root, change.End - 1);

        return tokens;
    }

    private static void AddTokenAt(List<SyntaxToken> tokens, SyntaxNode root, int position)
    {
        if(position >= root.FullSpan.End)
            return;

        var token = root.FindToken(position);

        foreach(var known in tokens)
        {
            if(known == token)
                return;
        }

        tokens.Add(token);
    }

    // Each node above the token can pass an expression whose text a method keeps; the compiler is asked only of one the change
    // reaches.
    private static bool IsInsideKeptText(SemanticModel model, SyntaxToken token, TextEdit change)
    {
        var child = (SyntaxNode)null;

        foreach(var node in token.Parent.AncestorsAndSelf())
        {
            var captured = CapturedText.At(node, child, token.Span);

            if(captured != null && Changes(change, captured.Expression) && captured.IsKeptBy(model))
                return true;

            child = node;
        }

        return false;
    }

    // The text of an expression runs from its first token to its last, white space and comments between them included. A change
    // that shares a character with it, or puts text inside it, changes it; a change beside it changes it unless it writes only
    // white space.
    private static bool Changes(TextEdit change, SyntaxNode expression)
    {
        var span = expression.Span;

        if(change.Start < span.End && change.End > span.Start)
            return true;

        if(change.Start > span.End || change.End < span.Start)
            return false;

        return !IsWhiteSpace(change.NewText);
    }

    private static bool IsWhiteSpace(string text)
    {
        foreach(var character in text)
        {
            if(!char.IsWhiteSpace(character))
                return false;
        }

        return true;
    }
}