namespace CF.Core.Ports;

/// <summary>The number of findings recorded for one rule.</summary>
public sealed record RecordedRuleCount(string RuleId, int Count);