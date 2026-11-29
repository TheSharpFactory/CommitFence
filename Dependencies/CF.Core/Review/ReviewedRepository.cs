using CF.Core.Changes;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// What a review of a repository adds to its result: the repository, the judgment of its layer directions, the one change
/// it read, and the address of its remote. A review of named files leaves them all out.
/// </summary>
internal sealed class ReviewedRepository
{
    public RepositoryLocation Repository { get; set; }

    public StructureJudgment Judgment { get; set; }

    // The change the review read when it read exactly one; null otherwise.
    public ChangeSet OnlyChange { get; set; }

    // The address of the remote the repository is hosted at; empty when it has none.
    public string RemoteAddress { get; set; } = string.Empty;
}