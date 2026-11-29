using CF.Core.Changes;
using CF.Core.Review;
using CF.Integration.Tests;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The review of the fix fixture for a push: the findings of a second tree are added when the scope pushes more than one ref.
/// </summary>
internal sealed class FixtureReviewResultByRefs
{
    private readonly FixReviewFixture _fixture;

    public FixtureReviewResultByRefs(FixReviewFixture fixture)
    {
        _fixture = fixture;
    }

    public ReviewResult Answer(ReviewScope scope)
    {
        return _fixture.Result(scope.PushedRefs.Refs.Count > 1);
    }
}