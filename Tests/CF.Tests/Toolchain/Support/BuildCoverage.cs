using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// Questions a test asks of the coverage a review reports.
/// </summary>
internal static class BuildCoverage
{
    public static Coverage SingleNamed(IReadOnlyList<Coverage> coverage, string label)
    {
        var matches = new List<Coverage>();

        foreach(var entry in coverage)
        {
            if(string.CompareOrdinal(entry.What, label) == 0)
                matches.Add(entry);
        }

        return Assert.Single(matches);
    }

    public static bool HasNamed(IReadOnlyList<Coverage> coverage, string label, CoverageStatus? status = null)
    {
        foreach(var entry in coverage)
        {
            if(string.CompareOrdinal(entry.What, label) != 0)
                continue;

            if(!status.HasValue || entry.Status == status.Value)
                return true;
        }

        return false;
    }

    public static bool HasUnreviewed(IReadOnlyList<Coverage> coverage)
    {
        foreach(var entry in coverage)
        {
            if(entry.Status != CoverageStatus.Reviewed)
                return true;
        }

        return false;
    }

    public static string ReviewEvidence(ReviewResult review)
    {
        var coverage = new List<string>();
        var findings = new List<string>();

        foreach(var entry in review.Coverage)
        {
            coverage.Add($"{entry.What}: {entry.Status} {entry.Reason}");
        }

        foreach(var finding in review.Findings)
        {
            findings.Add($"{finding.RuleId} {finding.Severity} {finding.File}:{finding.Line}");
        }

        return $"the review ended {review.ExitCode}: " + string.Join("; ", coverage) + " | " + string.Join("; ", findings);
    }
}