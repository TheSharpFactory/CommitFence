using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.Analysis.Fixing;

/// <summary>
/// The fifth proof: no other active rule reports a place it did not report before. The places each reports are found in the text
/// alone, before and after, and each place of the fixed text is told back to the place it came from: it must have been reported
/// there before, and the places that came from one place may not be more than that place was.
/// </summary>
internal static class OtherRulesProof
{
    private static string NoKind { get; } = string.Empty;

    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static string Check(ProofInput input)
    {
        var fixedRule = input.Context.Input.Rule;

        foreach(var other in input.Context.Input.ActiveRules)
        {
            if(string.CompareOrdinal(other.Id, fixedRule.Id) == 0)
                continue;

            if(GivesANewPlace(input, other))
                return RunReasons.WouldBreak(other.Title);
        }

        return null;
    }

    private static bool GivesANewPlace(ProofInput input, RuleDefinition other)
    {
        var before = StartsOf(input.Original, other);
        var after = StartsOf(input.Fixed, other);
        var keys = new List<PlaceKey>();
        var allowed = new Dictionary<int, int>();

        foreach(var start in before)
        {
            keys.Add(new PlaceKey(NoKind, start));
            allowed.TryGetValue(start, out var count);
            allowed[start] = count + 1;
        }

        var origins = new PlaceOrigins(keys, input.Context.Trail);

        foreach(var start in after)
        {
            var origin = origins.OriginOf(NoKind, start);

            allowed.TryGetValue(origin, out var count);

            if(count == 0)
                return true;

            allowed[origin] = count - 1;
        }

        return false;
    }

    // Where each place the rule reports starts, in the text it was found in.
    private static List<int> StartsOf(FixWalk walk, RuleDefinition rule)
    {
        var judge = new RuleJudge(new RuleDefinition[] { rule });
        var starts = new List<int>();

        foreach(var finding in judge.Judge(walk.Walked))
        {
            if(finding.Line.HasValue && finding.Column.HasValue)
                starts.Add(walk.OffsetOf(finding.Line.Value, finding.Column.Value));
        }

        return starts;
    }
}