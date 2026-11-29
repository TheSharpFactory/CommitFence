using System.Threading;
using CF.Core.Changes;
using CF.Core.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The review the screen is given to run: it waits for the test to let it go, and then answers every scope with the one result it holds.
/// </summary>
internal sealed class GatedReviewResult
{
    private readonly ManualResetEventSlim _release;
    private readonly ReviewResult _result;

    public GatedReviewResult(ManualResetEventSlim release, ReviewResult result)
    {
        _release = release;
        _result = result;
    }

    public ReviewResult Answer(ReviewScope scope)
    {
        _release.Wait();
        return _result;
    }
}