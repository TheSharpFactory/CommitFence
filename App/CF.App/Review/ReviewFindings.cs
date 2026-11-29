using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.App.Review;

/// <summary>Counts and filters findings for the result shown on the Review screen.</summary>
internal static class ReviewFindings
{
    public static int BlockingCount(IReadOnlyList<Finding> findings)
    {
        var count = 0;

        foreach(var finding in findings)
        {
            if(finding.Severity == Severity.Block)
                count++;
        }

        return count;
    }

    public static IReadOnlyList<Finding> ForRule(IReadOnlyList<Finding> findings, string rule)
    {
        if(rule == null)
            return findings;

        var selected = new List<Finding>();

        foreach(var finding in findings)
        {
            if(string.CompareOrdinal(finding.RuleId, rule) == 0)
                selected.Add(finding);
        }

        return selected;
    }
}