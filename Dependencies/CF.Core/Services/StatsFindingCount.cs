namespace CF.Core.Services;

/// <summary>The period's findings for a rule, with its current description if it still exists.</summary>
public sealed record StatsFindingCount(string Id, long Count, StatsRule Rule);