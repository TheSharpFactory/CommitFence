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
        var broken = BrokenPlaces.Starts(input.Fixed, rule);

        foreach(var place in input.Context.Taken)
        {
            var reason = place.Write.IsPlainForm ? CheckGone(input, place, broken) : CheckPlace(input, place, artifacts);

            if(reason != null)
                return reason;
        }

        return CheckNothingNew(input, broken);
    }

    // A construct a plain form removed is not there to be read again: what has to hold is that no place that breaks the rule
    // starts where it stood, neither at the position it moved to nor at a position that came from it.
    private static string CheckGone(ProofInput input, TakenPlace place, HashSet<int> broken)
    {
        var line = input.Original.LineOf(place.OriginalStart);
        var now = input.Context.Trail.ToNow(place.OriginalStart);

        if(broken.Contains(now))
            return RunReasons.CodeChanged("the place at line " + line + " still breaks the rule after the fix");

        foreach(var start in broken)
        {
            if(input.Context.Trail.ToOriginal(start) == place.OriginalStart)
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

        return CheckFollows(input.Context.Input.Rule, artifact, place.Write, line);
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

    private static string CheckFollows(RuleDefinition rule, Artifact artifact, PlaceWrite write, int line)
    {
        if(rule.Forbid)
            return null;

        var verdict = RuleTrial.JudgeArtifact(rule.WithoutPaths(), artifact);

        if(verdict.Outcome == TryOutcome.FollowsIt)
            return null;

        if(verdict.Outcome == TryOutcome.NotCovered && HasLeftTheWhere(rule, artifact, write))
            return null;

        return RunReasons.CodeChanged("the place at line " + line + " does not follow the rule after the fix: " + verdict.Reason);
    }

    // A rule that requires may name a word in its where and in its require: the fix gives the word what the require asks, and the
    // place then leaves the where. That is accepted only when the where condition that no longer holds is on a word the fix wrote
    // and every require condition holds, so the place is no longer one the rule judges and it is not broken.
    private static bool HasLeftTheWhere(RuleDefinition rule, Artifact artifact, PlaceWrite write)
    {
        foreach(var condition in rule.Require)
        {
            var property = artifact.FindProperty(condition.PropertyName);

            if(property == null || !condition.IsMetBy(property.Value))
                return false;
        }

        foreach(var condition in rule.Where)
        {
            var property = artifact.FindProperty(condition.PropertyName);

            if(property != null && !condition.IsMetBy(property.Value) && !IsWritten(write, condition.PropertyName))
                return false;
        }

        return true;
    }

    private static bool IsWritten(PlaceWrite write, string property)
    {
        foreach(var asked in write.Values)
        {
            if(string.CompareOrdinal(asked.Property, property) == 0)
                return true;
        }

        return false;
    }

    private static string CheckNothingNew(ProofInput input, HashSet<int> broken)
    {
        var rule = input.Context.Input.Rule;
        var before = BrokenPlaces.Starts(input.Original, rule);

        foreach(var start in broken)
        {
            if(!before.Contains(input.Context.Trail.ToOriginal(start)))
                return RunReasons.CodeChanged("the rule reports a place at line " + input.Fixed.LineOf(start) + " that it did not report before");
        }

        return null;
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