using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// The third proof: read again, each place fixed by a writer has the value the writer was asked for; judged again, a place
/// fixed for a rule that requires follows the rule; a construct a plain form removed is no longer there to break the rule; and
/// the rule reports no place it did not report before.
/// </summary>
internal static class ValueProof
{
    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static string Check(ProofInput input)
    {
        var rule = input.Context.Input.Rule;
        var artifacts = BrokenPlaces.Judgeable(input.Fixed, rule);
        var broken = BrokenPlaces.Find(input.Fixed, rule);

        foreach(var place in input.Context.Taken)
        {
            var reason = place.Write.IsPlainForm ? CheckGone(input, place, broken) : CheckPlace(input, place, artifacts);

            if(reason != null)
                return reason;
        }

        return CheckNothingNew(input, broken);
    }

    // A construct a plain form removed is not there to be read again: what has to hold is that no place of its kind that breaks
    // the rule starts where it stood, neither at the position it moved to nor at a position that came from it. A place of another
    // kind that starts there is another place.
    private static string CheckGone(ProofInput input, TakenPlace place, List<BrokenPlace> broken)
    {
        var line = input.Original.LineOf(place.OriginalStart);
        var now = input.Context.Trail.ToNow(place.OriginalStart);

        foreach(var remaining in broken)
        {
            if(string.CompareOrdinal(PlaceKey.KindOf(remaining.Artifact), place.Key.Kind) != 0)
                continue;

            if(remaining.Start == now || input.Context.KeyOf(remaining).Start == place.OriginalStart)
                return RunReasons.CodeChanged("the place at line " + line + " still breaks the rule after the fix");
        }

        return null;
    }

    private static string CheckPlace(ProofInput input, TakenPlace place, List<Artifact> artifacts)
    {
        var start = input.Context.Trail.ToNow(place.OriginalStart);
        var line = input.Original.LineOf(place.OriginalStart);
        var artifact = Find(input.Fixed, artifacts, place.Artifact.Type, start);

        // A fix that takes out the first token of the place leaves the position in white space or in a comment: the place now
        // starts at the next token.
        if(artifact == null)
            artifact = Find(input.Fixed, artifacts, place.Artifact.Type, PlaceStart.NextToken(input.Fixed.Tree, start));

        if(artifact == null)
            return RunReasons.CodeChanged("the place at line " + line + " cannot be read again");

        foreach(var asked in place.Write.Values)
        {
            var reason = CheckValue(artifact, asked, line);

            if(reason != null)
                return reason;
        }

        return CheckFollows(input.Context.Input.Rule, artifact, line);
    }

    private static string CheckValue(Artifact artifact, WrittenValue asked, int line)
    {
        var property = artifact.FindProperty(asked.Property);

        if(property == null)
            return RunReasons.CodeChanged("the place at line " + line + " cannot be read again");

        if(property.Value.Equals(asked.Value))
            return null;

        return RunReasons.CodeChanged("the place at line " + line + " has " + asked.Property + " " + property.Value + ", not " + asked.Value + " as asked");
    }

    private static string CheckFollows(RuleDefinition rule, Artifact artifact, int line)
    {
        if(rule.Forbid)
            return null;

        var verdict = RuleTrial.JudgeArtifact(rule.WithoutPaths(), artifact);

        if(verdict.Outcome == TryOutcome.FollowsIt)
            return null;

        if(verdict.Outcome == TryOutcome.NotCovered && HoldsEveryRequire(rule, artifact))
            return null;

        return RunReasons.CodeChanged("the place at line " + line + " does not follow the rule after the fix: " + verdict.Reason);
    }

    // A rule that requires may name a word in its where and in its require, or two words that read the same tokens: the fix gives the
    // word what the require asks, and the place then leaves the where. The place is then no longer one the rule judges, and it is
    // not broken when every require condition holds on it read back. That only the tokens the writer declared changed is shown by the
    // proof of the tokens.
    private static bool HoldsEveryRequire(RuleDefinition rule, Artifact artifact)
    {
        foreach(var condition in rule.Require)
        {
            var property = artifact.FindProperty(condition.PropertyName);

            if(property == null || !condition.IsMetBy(property.Value))
                return false;
        }

        return true;
    }

    // The rule reports no place that stands for a place it did not report before: each place now is told back to the place it
    // came from, which the original text reported too, and no place counts more than once. A place the run counts as fixed
    // reports no place at all where it stood.
    private static string CheckNothingNew(ProofInput input, List<BrokenPlace> broken)
    {
        var before = new HashSet<string>(StringComparer.Ordinal);
        var counted = new HashSet<string>(StringComparer.Ordinal);

        foreach(var key in input.Context.OriginalPlaces)
        {
            before.Add(key.Id);
        }

        foreach(var place in broken)
        {
            var key = input.Context.KeyOf(place);
            var reason = CheckOrigin(input, place, key, before);

            if(reason == null && !counted.Add(key.Id))
                reason = NewPlace(input, place);

            if(reason != null)
                return reason;
        }

        return null;
    }

    private static string CheckOrigin(ProofInput input, BrokenPlace place, PlaceKey key, HashSet<string> before)
    {
        if(!before.Contains(key.Id))
            return NewPlace(input, place);

        foreach(var taken in input.Context.Taken)
        {
            if(string.CompareOrdinal(taken.Key.Id, key.Id) != 0)
                continue;

            if(place.Start != input.Context.Trail.ToNow(key.Start))
                return NewPlace(input, place);

            return RunReasons.CodeChanged("the place at line " + input.Original.LineOf(key.Start) + " still breaks the rule after the fix");
        }

        return null;
    }

    private static string NewPlace(ProofInput input, BrokenPlace place)
    {
        return RunReasons.CodeChanged("the rule reports a place at line " + input.Fixed.LineOf(place.Start) + " that it did not report before");
    }

    private static Artifact Find(FixWalk walk, List<Artifact> artifacts, string type, int start)
    {
        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, type) == 0 && walk.StartOf(artifact) == start)
                return artifact;
        }

        return null;
    }
}