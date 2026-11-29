using System.Collections.Generic;
using System.Globalization;

namespace CF.Core.Services;

/// <summary>The median full review, the longest review and four bands for the whole period.</summary>
public sealed record StatsTiming
{
    /// <summary>Creates a stats timing.</summary>
    /// <param name="typicalMilliseconds">The median full review duration in milliseconds, or null when no full review ran.</param>
    /// <param name="slowest">The slowest review, or null when there were no reviews.</param>
    /// <param name="bands">The review counts and details in each duration band.</param>
    public StatsTiming(double? typicalMilliseconds, StatsReviewTime slowest, IReadOnlyList<StatsTimeBand> bands)
    {
        TypicalMilliseconds = typicalMilliseconds;
        Slowest = slowest;
        Bands = bands;
    }

    /// <summary>The median full review duration in milliseconds, or null when no full review ran.</summary>
    public double? TypicalMilliseconds { get; init; }

    /// <summary>The slowest review, or null when there were no reviews.</summary>
    public StatsReviewTime Slowest { get; init; }

    /// <summary>The review counts and details in each duration band.</summary>
    public IReadOnlyList<StatsTimeBand> Bands { get; init; }

    /// <summary>Formats a duration consistently on the Dashboard and the command line.</summary>
    /// <param name="milliseconds">The duration in milliseconds.</param>
    /// <returns>The duration as seconds with a unit suffix.</returns>
    public static string Seconds(double milliseconds)
    {
        return (milliseconds / 1000).ToString("0.#", CultureInfo.InvariantCulture) + " s";
    }
}