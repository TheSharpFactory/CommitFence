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
        var marker = ("error " + ruleId + ":").AsSpan();
        var rest = output.AsSpan();
        var count = 0;
        var start = rest.IndexOf(marker, StringComparison.Ordinal);

        while(start >= 0)
        {
            count++;
            rest = rest.Slice(start + marker.Length);
            start = rest.IndexOf(marker, StringComparison.Ordinal);
        }

        return count;
    }
}