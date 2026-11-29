namespace CF.Core.Ports;

/// <summary>The number of findings recorded for one rule.</summary>
public sealed record RecordedRuleCount
{
    /// <summary>
    /// Creates a rule count entry.
    /// </summary>
    /// <param name="ruleId">The identifier of the rule.</param>
    /// <param name="count">The number of findings recorded for that rule.</param>
    public RecordedRuleCount(string ruleId, int count)
    {
        RuleId = ruleId;
        Count = count;
    }

    /// <summary>The identifier of the rule.</summary>
    public string RuleId { get; init; }

    /// <summary>The number of findings recorded for the rule.</summary>
    public int Count { get; init; }
}