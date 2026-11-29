using CF.Core.Review;

namespace CF.Core.Services;

/// <summary>One review outcome group and the words shown for it.</summary>
public sealed record StatsReviewCount
{
    /// <summary>Creates a stats review count.</summary>
    /// <param name="kind">The outcome this count represents.</param>
    /// <param name="count">The number of reviews with the outcome.</param>
    /// <param name="label">The label that describes the outcome.</param>
    public StatsReviewCount(ReviewOutcome kind, int count, string label)
    {
        Kind = kind;
        Count = count;
        Label = label;
    }

    /// <summary>The outcome this count represents.</summary>
    public ReviewOutcome Kind { get; init; }

    /// <summary>The number of reviews with the outcome.</summary>
    public int Count { get; init; }

    /// <summary>The label that describes the outcome.</summary>
    public string Label { get; init; }
}