namespace CF.Core.Review;

/// <summary>
/// The number of findings one rule has in a review.
/// </summary>
public sealed record RuleCount
{
    /// <summary>Records the count for a rule.</summary>
    /// <param name="ruleId">The identifier of the rule.</param>
    /// <param name="count">How many findings it has.</param>
    public RuleCount(string ruleId, int count)
    {
        RuleId = ruleId;
        Count = count;
    }

    /// <summary>The identifier of the rule.</summary>
    public string RuleId { get; init; }

    /// <summary>How many findings the rule has.</summary>
    public int Count { get; init; }
}