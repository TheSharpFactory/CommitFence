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
    public IClock Clock { get; set; }

    /// <summary>Reads the repository.</summary>
    public IGit Git { get; set; }

    /// <summary>Keeps two reviews of one repository from running at once.</summary>
    public IReviewLock ReviewLock { get; set; }

    /// <summary>Keeps an update from replacing the program while a review runs.</summary>
    public IProgramLock ProgramLock { get; set; }

    /// <summary>Finds what each pushed ref, the staged content or a range changed.</summary>
    public ChangeResolver ChangeResolver { get; set; }

    /// <summary>Reviews one change set.</summary>
    public ChangeSetReview ChangeSetReview { get; set; }

    /// <summary>Keeps a repository's last judgment of layer directions; null keeps none.</summary>
    public IStructureJudgments StructureJudgments { get; set; }

    /// <summary>Keeps the history of the reviews of pushes; null keeps none.</summary>
    public IReviewHistory History { get; set; }
}