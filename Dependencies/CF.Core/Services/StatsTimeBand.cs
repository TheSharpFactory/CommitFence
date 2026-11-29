namespace CF.Core.Services;

/// <summary>One band of review durations and its accompanying sentence.</summary>
public sealed record StatsTimeBand(string Label, int Count, string Note);