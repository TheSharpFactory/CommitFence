using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// Decides, for one place and from the format of a rule alone, what has to change: the steps, or the reason there is none.
/// </summary>
internal static class FixDecider
{
    /// <summary>
    /// Decides the fix of one place.
    /// </summary>
    /// <param name="rule">The rule the artifact breaks.</param>
    /// <param name="need">What the artifact needs made true for the rule.</param>
    /// <param name="place">The place.</param>
    /// <param name="writers">The writers and plain forms to ask.</param>
    /// <returns>The steps to take, each a writer with its chosen value or a plain form, or the reason there is no fix.</returns>
    public static FixDecision Decide(RuleDefinition rule, ArtifactNeed need, Place place, WriterCatalog writers)
    {
        if(need.Forbids)
            return ForbiddingDecision.Decide(rule, need, place, writers);

        return DecideRequiring(rule, need, place, writers);
    }

    private static FixDecision DecideRequiring(RuleDefinition rule, ArtifactNeed need, Place place, WriterCatalog writers)
    {
        var steps = new List<FixStep>();
        var decided = new List<string>();

        foreach(var condition in need.Conditions)
        {
            if(decided.Contains(condition.PropertyName))
                continue;

            decided.Add(condition.PropertyName);

            var decision = PropertyWay.Find(rule, condition.PropertyName, place, writers).Decide();

            if(!decision.IsFix)
                return decision;

            steps.AddRange(decision.Steps);
        }

        return FixDecision.Fix(steps);
    }
}