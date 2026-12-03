using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// The proof of the text a called method receives: no change of the run, by any writer or plain form, changes the text of an
/// expression that a called method receives through a parameter marked CallerArgumentExpression, since that text is part of what
/// the program gets. Each change is read where it stands in the original text, and the compiler is asked of a call only when a
/// change lies inside an expression the call passes. Where the call does not resolve, whether it keeps the text is not known,
/// and the change is not accepted there.
/// </summary>
internal static class CapturedTextProof
{
    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static string Check(ProofInput input)
    {
        var root = input.Original.Tree.GetRoot();

        foreach(var change in input.Context.Trail.OriginalChanges())
        {
            foreach(var token in TokensAt(root, change))
            {
                var reason = CheckWayUp(input.Original.Model, token, change);

                if(reason != null)
                    return reason;
            }
        }

        return null;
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
    private static string CheckWayUp(SemanticModel model, SyntaxToken token, TextEdit change)
    {
        var child = (SyntaxNode)null;

        foreach(var node in token.Parent.AncestorsAndSelf())
        {
            var captured = CapturedText.At(node, child, token.Span);

            if(captured != null && Changes(change, captured.Expression))
            {
                var capture = captured.ReadFrom(model);

                if(capture == TextCapture.Kept)
                    return RunReasons.TextIsKept();

                if(capture == TextCapture.NotKnown)
                    return RunReasons.TextMayBeKept();
            }

            child = node;
        }

        return null;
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