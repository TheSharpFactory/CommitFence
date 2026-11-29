using CF.Core.Ports;

namespace CF.Core.Services;

/// <summary>The number of push reviews, and the number blocked, from one entry point.</summary>
public sealed record StatsSourceCount
{
    /// <summary>Creates a stats source count.</summary>
    /// <param name="source">Where the push review started.</param>
    /// <param name="total">The total number of reviews from the source.</param>
    /// <param name="blocked">The number of blocked reviews from the source.</param>
    public StatsSourceCount(ReviewSource source, int total, int blocked)
    {
        Source = source;
        Total = total;
        Blocked = blocked;
    }

    /// <summary>Where the push review started.</summary>
    public ReviewSource Source { get; init; }

    /// <summary>The total number of reviews from the source.</summary>
    public int Total { get; init; }

    /// <summary>The number of blocked reviews from the source.</summary>
    public int Blocked { get; init; }
}