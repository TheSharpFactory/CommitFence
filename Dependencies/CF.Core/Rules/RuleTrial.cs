using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Core.Rules;

/// <summary>
/// Judges each artifact of a rule's type in some code: the rule breaks it, follows it, or does not cover it, with the
/// reason in words.
/// </summary>
/// <remarks>
/// The paths of the rule are not judged here: the caller knows where the code is.
/// </remarks>
public static class RuleTrial
{
    /// <summary>
    /// Judges every artifact of the rule's type, each with all the properties its conditions ask about.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="artifacts">The artifacts of the code, in source order.</param>
    /// <returns>One verdict for each artifact of the rule's type, in the order given.</returns>
    public static IReadOnlyList<ArtifactVerdict> Judge(RuleDefinition rule, IReadOnlyList<Artifact> artifacts)
    {
        var verdicts = new List<ArtifactVerdict>();

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, rule.ArtifactType) == 0)
                verdicts.Add(JudgeArtifact(rule, artifact));
        }

        return verdicts;
    }

    /// <summary>
    /// Judges one artifact of the rule's type: a where condition leaves it out, the rule forbids it, a required condition
    /// does not hold, or every required condition holds.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="artifact">The artifact, which has every property a required condition asks about.</param>
    /// <returns>The verdict.</returns>
    public static ArtifactVerdict JudgeArtifact(RuleDefinition rule, Artifact artifact)
    {
        var leftOut = FindLeftOut(rule, artifact);

        if(leftOut != null)
            return new ArtifactVerdict(TryOutcome.NotCovered, artifact.Span, leftOut);

        if(rule.Forbid)
            return new ArtifactVerdict(TryOutcome.BreaksIt, artifact.Span, "the rule forbids this " + rule.ArtifactType);

        var broken = FindFailure(rule.Require, artifact, "the rule requires");

        if(broken != null)
            return new ArtifactVerdict(TryOutcome.BreaksIt, artifact.Span, broken);

        return new ArtifactVerdict(TryOutcome.FollowsIt, artifact.Span, "every required condition holds");
    }

    /// <summary>
    /// What an artifact of the rule's type needs made true for the rule, judged as <see cref="JudgeArtifact" /> judges it.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="artifact">The artifact, which has every property a required condition asks about.</param>
    /// <returns>
    /// What the artifact needs, or nothing when the rule does not break it: every <c>require</c> condition that fails for
    /// a rule that requires, the <c>where</c> conditions for a rule that forbids.
    /// </returns>
    public static ArtifactNeed FindNeed(RuleDefinition rule, Artifact artifact)
    {
        if(FindLeftOut(rule, artifact) != null)
            return null;

        if(rule.Forbid)
            return new ArtifactNeed(true, rule.Where);

        var failed = new List<RuleCondition>();

        foreach(var condition in rule.Require)
        {
            if(!condition.IsMetBy(RuleEvaluator.ValueOf(condition.PropertyName, artifact)))
                failed.Add(condition);
        }

        if(failed.Count == 0)
            return null;

        return new ArtifactNeed(false, failed);
    }

    /// <summary>
    /// The reason a where condition leaves the artifact out of the rule, looking only at the conditions whose property the
    /// artifact has.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="artifact">The artifact.</param>
    /// <returns>The reason, or nothing when no condition that can be checked leaves the artifact out.</returns>
    public static string FindLeftOut(RuleDefinition rule, Artifact artifact)
    {
        foreach(var condition in rule.Where)
        {
            if(artifact.FindProperty(condition.PropertyName) == null)
                continue;

            var reason = FindFailure(new RuleCondition[] { condition }, artifact, "the rule looks only at");

            if(reason != null)
                return reason;
        }

        return null;
    }

    private static string FindFailure(IReadOnlyList<RuleCondition> conditions, Artifact artifact, string verb)
    {
        foreach(var condition in conditions)
        {
            var actual = RuleEvaluator.ValueOf(condition.PropertyName, artifact);

            if(!condition.IsMetBy(actual))
                return $"{condition.PropertyName} is {actual}, {verb} {Describe(condition)}";
        }

        return null;
    }

    private static string Describe(RuleCondition condition)
    {
        var values = string.Join(", ", condition.ExpectedValues);

        switch(condition.Comparison)
        {
            case Comparison.IsOneOf:
                return "one of " + values;
            case Comparison.IsNot:
            case Comparison.AtMost:
            case Comparison.AtLeast:
            case Comparison.Matches:
                return "that " + RuleSentence.Condition(condition);
            default:
                return values;
        }
    }
}