using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// Finds the artifacts of a walked text that break a rule, selecting them as a review does.
/// </summary>
internal static class BrokenPlaces
{
    private static string LanguageId { get; } = "csharp";

    /// <summary>Whether the rule is one the library judges: a rule of C#.</summary>
    /// <param name="rule">The rule.</param>
    public static bool IsCSharp(RuleDefinition rule)
    {
        return string.CompareOrdinal(rule.Language, LanguageId) == 0;
    }

    /// <summary>The artifacts of the rule's type that the rule is judged on: those that have every property its conditions name.</summary>
    /// <param name="walk">The walked text.</param>
    /// <param name="rule">The rule.</param>
    public static List<Artifact> Judgeable(FixWalk walk, RuleDefinition rule)
    {
        var ofType = new List<Artifact>();

        if(!IsCSharp(rule))
            return ofType;

        foreach(var artifact in walk.Walked.Artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, rule.ArtifactType) == 0)
                ofType.Add(artifact);
        }

        return RuleJudge.Judgeable(new JudgedRule(rule), ofType);
    }

    /// <summary>The places that break the rule, in the order the walker made them.</summary>
    /// <param name="walk">The walked text.</param>
    /// <param name="rule">The rule.</param>
    public static List<BrokenPlace> Find(FixWalk walk, RuleDefinition rule)
    {
        var places = new List<BrokenPlace>();
        var judged = new JudgedRule(rule);

        foreach(var artifact in Judgeable(walk, rule))
        {
            var need = RuleTrial.FindNeed(judged.Rule, artifact);

            if(need != null)
                places.Add(new BrokenPlace(artifact, need, walk.StartOf(artifact)));
        }

        return places;
    }

    /// <summary>The positions where the places that break the rule start.</summary>
    /// <param name="walk">The walked text.</param>
    /// <param name="rule">The rule.</param>
    public static HashSet<int> Starts(FixWalk walk, RuleDefinition rule)
    {
        var starts = new HashSet<int>();

        foreach(var place in Find(walk, rule))
        {
            starts.Add(place.Start);
        }

        return starts;
    }
}