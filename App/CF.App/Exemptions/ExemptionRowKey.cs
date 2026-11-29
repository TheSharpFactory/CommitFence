namespace CF.App.Exemptions;

/// <summary>
/// Groups exemptions in one file that share the same rule, trimmed reason and finding state.
/// </summary>
internal readonly record struct ExemptionRowKey
{
    public ExemptionRowKey(string ruleId, string reason, bool isFinding)
    {
        RuleId = ruleId;
        Reason = reason;
        IsFinding = isFinding;
    }

    public string RuleId { get; }

    public string Reason { get; }

    public bool IsFinding { get; }
}