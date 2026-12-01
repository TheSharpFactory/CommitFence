using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// The third proof: read again, each fixed place has the value the writer was asked for; judged again, a place fixed for a
/// rule that requires follows the rule; and the rule reports no place it did not report before.
/// </summary>
internal static class ValueProof
{
    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static string Check(ProofInput input)
    {
        var rule = input.Context.Input.Rule;
        var artifacts = BrokenPlaces.Judgeable(input.Fixed, rule);

        foreach(var place in input.Context.Taken)
        {
            var reason = CheckPlace(input, place, artifacts);

            if(reason != null)
                return reason;
        }

        return CheckNothingNew(input);
    }

    private static string CheckPlace(ProofInput input, TakenPlace place, List<Artifact> artifacts)
    {
        var start = input.Context.Trail.ToNow(place.OriginalStart);
        var line = input.Original.LineOf(place.OriginalStart);
        var artifact = Find(input.Fixed, artifacts, place.Artifact.Type, start);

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

        return RunReasons.CodeChanged("the place at line " + line + " does not follow the rule after the fix: " + verdict.Reason);
    }

    private static string CheckNothingNew(ProofInput input)
    {
        var rule = input.Context.Input.Rule;
        var before = BrokenPlaces.Starts(input.Original, rule);

        foreach(var start in BrokenPlaces.Starts(input.Fixed, rule))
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