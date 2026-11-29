using System.Collections.Generic;
using CF.Core.Findings;
using Xunit;

namespace CF.Tests.Review.Support;

/// <summary>
/// Helpers for inspecting findings and coverage entries returned by a review.
/// </summary>
internal static class ReviewResults
{
    public static Coverage SingleFailedCoverage(IReadOnlyList<Coverage> coverage)
    {
        var matches = new List<Coverage>();

        foreach(var entry in coverage)
        {
            if(entry.Status == CoverageStatus.Failed)
                matches.Add(entry);
        }

        return Assert.Single(matches);
    }

    public static bool HasFinding(IReadOnlyList<Finding> findings, string ruleId)
    {
        foreach(var finding in findings)
        {
            if(string.CompareOrdinal(finding.RuleId, ruleId) == 0)
                return true;
        }

        return false;
    }

    public static Finding SingleFinding(IReadOnlyList<Finding> findings, string ruleId)
    {
        var matches = new List<Finding>();

        foreach(var finding in findings)
        {
            if(string.CompareOrdinal(finding.RuleId, ruleId) == 0)
                matches.Add(finding);
        }

        return Assert.Single(matches);
    }
}