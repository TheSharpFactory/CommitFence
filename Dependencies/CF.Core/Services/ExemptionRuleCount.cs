namespace CF.Core.Services;

/// <summary>How many exemptions name one rule, and how many of them have no reason.</summary>
/// <param name="RuleId">The rule the exemptions name.</param>
/// <param name="Count">All of them.</param>
/// <param name="WithoutReason">The ones that are findings: an allow comment with no reason.</param>
public sealed record ExemptionRuleCount(string RuleId, int Count, int WithoutReason);