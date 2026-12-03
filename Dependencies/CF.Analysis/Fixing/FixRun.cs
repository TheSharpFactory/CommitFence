using System.Collections.Generic;
using CF.Core.Fixes;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// One run of a fix: a rule and a text in, the fixed and proven text out. An attempt walks the text, changes each place that breaks
/// the rule, and proves the final text against the original. When a proof that names its places refuses some, the run is made
/// again without them. When a proof of the whole fails, the places that cannot be kept are found by running parts of them on
/// their own, and the run is made again without them, its proofs run on the whole; when no place can be told apart, the original
/// text comes back.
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

        var left = new NotFixedPlaces();
        var recovered = Recover(original, kind, first, left);

        if(recovered == null)
            return Rejected(first, left);

        return Succeeded(recovered);
    }

    // A proof failed for the places taken together. The places a proof names are left alone and the run is made again, until no
    // proof names one; when a proof of the whole still fails, the places that cannot be kept are found, and the run is made again
    // without them, with every proof run on the whole. Nothing when no place can be told apart, or the new run fails too: then
    // the reason of each place the run took is noted in left.
    private FixAttempt Recover(FixWalk original, SourceCodeKind kind, FixAttempt failed, NotFixedPlaces left)
    {
        var attempt = failed;

        // Each run takes none of the places named before, so a place is named once and the runs come to an end.
        while(attempt.Refused.Count > 0)
        {
            left.CopyFrom(attempt.Refused);
            attempt = RunWithout(original, kind, left);
        }

        if(attempt.Failure == null)
            return attempt;

        var search = new PlaceSearch(_input, original, kind, Copy(left));
        var found = search.Find(attempt);

        if(found.Count > 0 && found.Count < search.CandidateCount)
        {
            var excluded = Copy(left);

            excluded.CopyFrom(found);

            var recovered = RunWithout(original, kind, excluded);

            if(recovered.Failure == null && recovered.Context.Taken.Count > 0)
                return recovered;
        }

        // Nothing is kept: a place the search did not look at says so, and every other place the run took has the reason of the
        // proof that failed for it.
        left.CopyFrom(search.NotTried);
        NoteTheRest(attempt, left);

        return null;
    }

    private static void NoteTheRest(FixAttempt failed, NotFixedPlaces left)
    {
        foreach(var place in failed.Context.Taken)
        {
            if(left.Find(place.Key) == null)
                left.Note(place.Key, failed.Failure);
        }
    }

    private FixAttempt RunWithout(FixWalk original, SourceCodeKind kind, NotFixedPlaces left)
    {
        var attempt = new FixAttempt(_input, original, kind, Copy(left));

        attempt.Run();

        return attempt;
    }

    private static NotFixedPlaces Copy(NotFixedPlaces places)
    {
        var copy = new NotFixedPlaces();

        copy.CopyFrom(places);

        return copy;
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
    // proof, or the reason it was left alone with when the places were told apart. The places are those of the original text, with
    // the reasons of their own decisions where they have one.
    private FixedCode Rejected(FixAttempt attempt, NotFixedPlaces left)
    {
        var context = attempt.Context;
        var places = new NotFixedPlaces();

        foreach(var key in context.OriginalPlaces)
        {
            if(context.IsLeftAlone(key.Start))
                continue;

            var reason = context.Reasons.Find(key);

            if(reason == null || IsTaken(context, key))
                reason = ReasonLeft(left, key, attempt.Failure);

            places.Note(key, reason);
        }

        return Answer(_input.Text, new List<int>(), places.ToAnswer(context.Original), new List<string>());
    }

    private static string ReasonLeft(NotFixedPlaces left, PlaceKey key, string failure)
    {
        var reason = left.Find(key);

        return reason == null ? failure : reason;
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