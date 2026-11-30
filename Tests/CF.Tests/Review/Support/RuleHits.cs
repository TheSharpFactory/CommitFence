using System;

namespace CF.Tests.Review.Support;

/// <summary>
/// Counts the findings of a rule in what a review wrote.
/// </summary>
internal static class RuleHits
{
    /// <summary>
    /// How many finding lines (the ones that read <c>error RULE:</c>) the text of the review holds for the rule; the
    /// summary line that names the rule is not one.
    /// </summary>
    public static int Count(string output, string ruleId)
    {
        var marker = "error " + ruleId + ":";
        var count = 0;
        var start = output.IndexOf(marker, StringComparison.Ordinal);

        while(start >= 0)
        {
            count++;
            start = output.IndexOf(marker, start + marker.Length, StringComparison.Ordinal);
        }

        return count;
    }
}