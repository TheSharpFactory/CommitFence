namespace CF.Core.Services;

/// <summary>
/// How long one review took, and whether it was recorded as a full review (one that was not asked quick) rather than a quick one.
/// </summary>
internal sealed class StatsTimedReview
{
    public StatsTimedReview(StatsReviewTime time, bool full)
    {
        Time = time;
        Full = full;
    }

    public StatsReviewTime Time { get; }

    public bool Full { get; }
}