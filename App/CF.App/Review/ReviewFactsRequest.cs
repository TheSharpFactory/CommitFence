using CF.Core.Review;

namespace CF.App.Review;

/// <summary>The reviewed result and the selection its verdict describes.</summary>
internal sealed class ReviewFactsRequest
{
    public ReviewResult Result { get; init; }

    public int FilesWithFindings { get; init; }

    public int? FilesOfRule { get; init; }

    public ReviewKind Kind { get; init; } = ReviewKind.Push;

    public string HeadCommit { get; init; } = string.Empty;
}