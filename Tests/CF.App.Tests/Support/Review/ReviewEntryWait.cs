using Xunit;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The wait of a test, on the thread that runs it, until the review of the host has begun.
/// </summary>
internal sealed class ReviewEntryWait
{
    private readonly FakeReviewService _review;

    public ReviewEntryWait(FakeReviewService review)
    {
        _review = review;
    }

    public void Run()
    {
        _review.Entered.Wait(TestContext.Current.CancellationToken);
    }
}