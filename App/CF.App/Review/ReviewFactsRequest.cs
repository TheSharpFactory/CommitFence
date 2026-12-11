using CF.Core.Review;

namespace CF.App.Review;

/// <summary>The reviewed result and the selection its verdict describes.</summary>
internal sealed class ReviewFactsRequest
{
    /// <summary>
    /// The first fact of an unstaged review: what it read. No commit names it, since the files were read on disk.
    /// </summary>
    public static string WorkingCopyFact { get; } = "On disk, against the staged copy";

    public ReviewResult Result { get; init; }

    public int FilesWithFindings { get; init; }

    public int? FilesOfRule { get; init; }

    public ReviewKind Kind { get; init; } = ReviewKind.Push;

    public string HeadCommit { get; init; } = string.Empty;
}