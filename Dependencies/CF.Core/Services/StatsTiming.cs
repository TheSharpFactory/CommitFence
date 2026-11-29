using System.Collections.Generic;
using System.Globalization;

namespace CF.Core.Services;

/// <summary>The median full review, the longest review and four bands for the whole period.</summary>
public sealed record StatsTiming(double? TypicalMilliseconds, StatsReviewTime Slowest, IReadOnlyList<StatsTimeBand> Bands)
{
    /// <summary>Formats a duration consistently on the Dashboard and the command line.</summary>
    public static string Seconds(double milliseconds)
    {
        return (milliseconds / 1000).ToString("0.#", CultureInfo.InvariantCulture) + " s";
    }
}