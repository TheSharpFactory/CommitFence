using CF.Core.Changes;
using CF.Core.Review;

namespace CF.Tests.Review.Support;

/// <summary>
/// Runs a range review on a harness so it can be started on a worker thread.
/// </summary>
internal sealed class RangeReviewWork
{
    private readonly ReviewHarness _harness;
    private readonly string _baseCommit;
    private readonly string _headCommit;

    public RangeReviewWork(ReviewHarness harness, string baseCommit, string headCommit)
    {
        _harness = harness;
        _baseCommit = baseCommit;
        _headCommit = headCommit;
    }

    public ReviewResult Run()
    {
        return _harness.Service().ReviewChanges(_harness.RepositoryFolder, ReviewScope.ForRange(_baseCommit, _headCommit), null);
    }
}