using CF.Core.Changes;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// What a review of a repository's trees works with: the clock, git, the locks, the finder of changes, the
/// review of one change set, and where judgments of layers and the history of reviews are kept.
/// </summary>
public sealed class TreeReviewParts
{
    /// <summary>The clock.</summary>
    public IClock Clock { get; init; }

    /// <summary>Reads the repository.</summary>
    public IGit Git { get; init; }

    /// <summary>Keeps two reviews that build in one repository from running at once. No review of a tree builds any more, so this review takes none.</summary>
    public IReviewLock ReviewLock { get; init; }

    /// <summary>Keeps an update from replacing the program while a review runs.</summary>
    public IProgramLock ProgramLock { get; init; }

    /// <summary>Finds what each pushed ref, the staged content or a range changed.</summary>
    public ChangeResolver ChangeResolver { get; init; }

    /// <summary>Reviews one change set.</summary>
    public ChangeSetReview ChangeSetReview { get; init; }

    /// <summary>Keeps a repository's last judgment of layer directions; null keeps none.</summary>
    public IStructureJudgments StructureJudgments { get; init; }

    /// <summary>Keeps the history of the reviews of pushes; null keeps none.</summary>
    public IReviewHistory History { get; init; }
}