using System.Collections.Generic;
using CF.Core.Fixes;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// One run of a fix: a rule and a text in, the fixed and proven text out. An attempt walks the text, changes each place that breaks
/// the rule, and proves the final text against the original. When a proof fails, the places that cannot be kept are found by
/// running parts of them on their own, and the run is made again without them, its proofs run on the whole; when no place can be
/// told apart, the original text comes back.
/// </summary>
internal sealed class FixRun
{
    private readonly FixInput _input;

    public FixRun(FixInput input)
    {
        _input = input;
    }

    /// <summary>Runs the fix.</summary>
    public FixedCode Run()
    {
        if(!BrokenPlaces.IsCSharp(_input.Rule))
            return Answer(_input.Text, new List<int>(), new List<PlaceNotFixed>(), new List<string>());

        var tree = FixParsing.Parse(_input.Text, SourceCodeKind.Regular);
        var switched = FixParsing.FirstIfDirective(tree);

        if(switched >= 0)
            return Stopped(tree, switched, RunReasons.SwitchedBySymbol());

        if(!TryKindOf(tree, out var kind))
            return Stopped(tree, FixParsing.FirstError(tree).Location.SourceSpan.Start, RunReasons.DoesNotParse());

        return Fix(kind);
    }

    private FixedCode Fix(SourceCodeKind kind)
    {
        var original = FixWalker.Walk(_input.Text, kind, _input);
        var first = new FixAttempt(_input, original, kind, new NotFixedPlaces());

        first.Run();

        if(first.Context.Taken.Count == 0)
            return Answer(_input.Text, new List<int>(), Remaining(first).ToAnswer(original), new List<string>());

        if(first.Failure == null)
            return Succeeded(first);

        var recovered = Recover(original, kind, first);

        if(recovered == null)
            return Rejected(first);

        return Succeeded(recovered);
    }

    // A proof failed for the places taken together: the places that cannot be kept are found, and the run is made again without
    // them, with every proof run on the whole. Nothing when no place can be told apart, or the new run fails too.
    private FixAttempt Recover(FixWalk original, SourceCodeKind kind, FixAttempt failed)
    {
        var search = new PlaceSearch(_input, original, kind);
        var left = search.Find(failed);

        if(left.Count == 0 || left.Count >= search.CandidateCount)
            return null;

        var attempt = new FixAttempt(_input, original, kind, left);

        attempt.Run();

        if(attempt.Failure != null || attempt.Context.Taken.Count == 0)
            return null;

        return attempt;
    }

    private static FixedCode Succeeded(FixAttempt attempt)
    {
        var context = attempt.Context;
        var keys = new List<PlaceKey>();
        var effects = new List<string>();

        foreach(var place in context.Taken)
        {
            if(!HasKey(keys, place.Key))
                keys.Add(place.Key);

            foreach(var effect in place.Write.Effects)
            {
                if(!Has(effects, effect))
                    effects.Add(effect);
            }
        }

        keys.Sort(new PlaceKeyOrder());

        var lines = new List<int>();

        foreach(var key in keys)
        {
            lines.Add(context.Original.LineOf(key.Start));
        }

        return Answer(attempt.Current.Text, lines, Remaining(attempt).ToAnswer(context.Original), effects);
    }

    private static bool HasKey(List<PlaceKey> keys, PlaceKey key)
    {
        foreach(var known in keys)
        {
            if(string.CompareOrdinal(known.Id, key.Id) == 0)
                return true;
        }

        return false;
    }

    private static bool Has(List<string> sentences, string sentence)
    {
        foreach(var known in sentences)
        {
            if(string.CompareOrdinal(known, sentence) == 0)
                return true;
        }

        return false;
    }

    // Nothing is fixed: the original text comes back, and every place of it that was to be fixed or was waiting has the reason of the
    // proof. The places are those of the original text, with the reasons of their own decisions where they have one.
    private FixedCode Rejected(FixAttempt attempt)
    {
        var context = attempt.Context;
        var places = new NotFixedPlaces();

        foreach(var key in context.OriginalPlaces)
        {
            if(context.IsLeftAlone(key.Start))
                continue;

            var reason = context.Reasons.Find(key);

            if(reason == null || IsTaken(context, key))
                reason = attempt.Failure;

            places.Note(key, reason);
        }

        return Answer(_input.Text, new List<int>(), places.ToAnswer(context.Original), new List<string>());
    }

    private static bool IsTaken(FixContext context, PlaceKey key)
    {
        foreach(var place in context.Taken)
        {
            if(string.CompareOrdinal(place.Key.Id, key.Id) == 0)
                return true;
        }

        return false;
    }

    // The places still breaking the rule in the text now, each with the reason of its last decision.
    private static NotFixedPlaces Remaining(FixAttempt attempt)
    {
        var context = attempt.Context;
        var places = new NotFixedPlaces();

        foreach(var place in BrokenPlaces.Find(attempt.Current, context.Input.Rule))
        {
            var key = context.KeyOf(place);

            if(context.IsLeftAlone(key.Start))
                continue;

            var reason = context.Reasons.Find(key);

            places.Note(key, reason == null ? RunReasons.StillBroken() : reason);
        }

        return places;
    }

    private bool TryKindOf(SyntaxTree regular, out SourceCodeKind kind)
    {
        kind = SourceCodeKind.Regular;

        if(FixParsing.FirstError(regular) == null)
            return true;

        if(!_input.IsFragment)
            return false;

        kind = SourceCodeKind.Script;

        return FixParsing.FirstError(FixParsing.Parse(_input.Text, SourceCodeKind.Script)) == null;
    }

    private FixedCode Stopped(SyntaxTree tree, int position, string reason)
    {
        var point = FixParsing.PointOf(tree, position);
        var places = new List<PlaceNotFixed>
        {
            new PlaceNotFixed(point.Line, point.Column, reason)
        };

        return Answer(_input.Text, new List<int>(), places, new List<string>());
    }

    private static FixedCode Answer(string text, IReadOnlyList<int> fixedLines, IReadOnlyList<PlaceNotFixed> notFixed, IReadOnlyList<string> changes)
    {
        return new FixedCode
        {
            Text = text,
            Fixed = fixedLines,
            NotFixed = notFixed,
            Changes = changes
        };
    }
}