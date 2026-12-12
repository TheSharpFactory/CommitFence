using CF.Core.Changes;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// What a review of a repository works with: the clock, git, the lock against an update, the finder of changes, the review
/// of one change set, the review of the unstaged changes, and where the history of reviews is kept.
/// </summary>
public sealed class TreeReviewParts
{
    /// <summary>The clock.</summary>
    public IClock Clock { get; init; }

    /// <summary>Reads the repository.</summary>
    public IGit Git { get; init; }

    /// <summary>Keeps an update from replacing the program while a review runs.</summary>
    public IProgramLock ProgramLock { get; init; }

    /// <summary>Finds what each pushed ref, the staged content or a range changed.</summary>
    public ChangeResolver ChangeResolver { get; init; }

    /// <summary>Reviews one change set.</summary>
    public ChangeSetReview ChangeSetReview { get; init; }

    /// <summary>Keeps the history of the reviews of pushes; null keeps none.</summary>
    public IReviewHistory History { get; init; }

    /// <summary>
    /// Reviews what the working folder changed and is not staged; null makes every review of unstaged changes incomplete,
    /// with the reason.
    /// </summary>
    public UnstagedFileReview UnstagedReview { get; init; }
}