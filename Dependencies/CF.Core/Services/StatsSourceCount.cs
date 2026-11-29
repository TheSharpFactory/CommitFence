using CF.Core.Ports;

namespace CF.Core.Services;

/// <summary>The number of push reviews, and the number blocked, from one entry point.</summary>
public sealed record StatsSourceCount(ReviewSource Source, int Total, int Blocked);