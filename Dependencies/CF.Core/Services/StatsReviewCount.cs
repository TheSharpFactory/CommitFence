using CF.Core.Review;

namespace CF.Core.Services;

/// <summary>One review outcome group and the words shown for it.</summary>
public sealed record StatsReviewCount(ReviewOutcome Kind, int Count, string Label);