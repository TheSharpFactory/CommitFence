using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// The fifth proof: no other active rule reports a place it did not report before. The places each reports are counted
/// before and after, in the text alone.
/// </summary>
internal static class OtherRulesProof
{
    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static string Check(ProofInput input)
    {
        var fixedRule = input.Context.Input.Rule;

        foreach(var other in input.Context.Input.ActiveRules)
        {
            if(string.CompareOrdinal(other.Id, fixedRule.Id) == 0)
                continue;

            if(CountOf(input.Fixed, other) > CountOf(input.Original, other))
                return RunReasons.WouldBreak(other.Title);
        }

        return null;
    }

    private static int CountOf(FixWalk walk, RuleDefinition rule)
    {
        var judge = new RuleJudge(new RuleDefinition[] { rule });

        return judge.Judge(walk.Walked).Count;
    }
}