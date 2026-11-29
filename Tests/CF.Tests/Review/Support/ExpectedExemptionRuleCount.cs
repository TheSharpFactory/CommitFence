namespace CF.Tests.Review.Support;

/// <summary>
/// One expected exemption count per rule in <see cref="ExemptionTests" />.
/// </summary>
internal sealed record ExpectedExemptionRuleCount
{
    public ExpectedExemptionRuleCount(string ruleId, int count, int withoutReason)
    {
        RuleId = ruleId;
        Count = count;
        WithoutReason = withoutReason;
    }

    public string RuleId { get; }

    public int Count { get; }

    public int WithoutReason { get; }
}