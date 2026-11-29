using CF.Core.Changes;
using CF.Core.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The review the Review screen is given to run: it answers every scope with the one result it holds.
/// </summary>
internal sealed class FixedReviewResult
{
    private readonly ReviewResult _result;

    public FixedReviewResult(ReviewResult result)
    {
        _result = result;
    }

    public ReviewResult Answer(ReviewScope scope)
    {
        return _result;
    }
}