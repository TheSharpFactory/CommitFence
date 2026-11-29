using System.Collections.Generic;
using CF.App.Review;
using Xunit;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The rows of the rule counts of the Review screen, found by the rule they stand for.
/// </summary>
internal static class RuleRows
{
    public static RuleRowViewModel SingleOf(ReviewRuleCountViewModel counts, string ruleId)
    {
        var matches = new List<RuleRowViewModel>();

        foreach(var row in counts.Rows)
        {
            if(string.CompareOrdinal(row.RuleId, ruleId) == 0)
                matches.Add(row);
        }

        return Assert.Single(matches);
    }
}