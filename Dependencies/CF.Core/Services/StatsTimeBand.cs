namespace CF.Core.Services;

/// <summary>One band of review durations and its accompanying sentence.</summary>
public sealed record StatsTimeBand
{
    /// <summary>Creates a stats time band.</summary>
    /// <param name="label">The duration band label.</param>
    /// <param name="count">The number of reviews in the band.</param>
    /// <param name="note">The details to display for the band.</param>
    public StatsTimeBand(string label, int count, string note)
    {
        Label = label;
        Count = count;
        Note = note;
    }

    /// <summary>The duration band label.</summary>
    public string Label { get; init; }

    /// <summary>The number of reviews in the band.</summary>
    public int Count { get; init; }

    /// <summary>The details to display for the band.</summary>
    public string Note { get; init; }
}