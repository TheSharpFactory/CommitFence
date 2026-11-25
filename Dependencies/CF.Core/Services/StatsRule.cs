using CF.Core.Findings;

namespace CF.Core.Services;

/// <summary>A current rule and how it affects a push.</summary>
public sealed record StatsRule(string Id, string? Title, bool FromFile, Severity? Effect);

/// <summary>The period's findings for a rule, with its current description if it still exists.</summary>
public sealed record StatsFindingCount(string Id, long Count, StatsRule? Rule);
