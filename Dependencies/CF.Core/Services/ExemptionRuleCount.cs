namespace CF.Core.Services;

/// <summary>How many exemptions name one rule, and how many of them have no reason.</summary>
public sealed record ExemptionRuleCount
{
    /// <summary>Creates a exemption rule count.</summary>
    /// <param name="ruleId">The identifier of the exempted rule.</param>
    /// <param name="count">The number of exemptions for the rule.</param>
    /// <param name="withoutReason">The number of exemptions with no reason.</param>
    public ExemptionRuleCount(string ruleId, int count, int withoutReason)
    {
        RuleId = ruleId;
        Count = count;
        WithoutReason = withoutReason;
    }

    /// <summary>The identifier of the exempted rule.</summary>
    public string RuleId { get; init; }

    /// <summary>The number of exemptions for the rule.</summary>
    public int Count { get; init; }

    /// <summary>The number of exemptions with no reason.</summary>
    public int WithoutReason { get; init; }
}