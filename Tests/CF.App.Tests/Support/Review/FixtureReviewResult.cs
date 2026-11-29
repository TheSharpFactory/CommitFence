using CF.Core.Changes;
using CF.Core.Review;
using CF.Integration.Tests;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The review of the fix fixture that every scope is given: its findings, with the extra ref (a second tree) or without.
/// </summary>
internal sealed class FixtureReviewResult
{
    private readonly FixReviewFixture _fixture;
    private readonly bool _multipleTrees;

    public FixtureReviewResult(FixReviewFixture fixture, bool multipleTrees)
    {
        _fixture = fixture;
        _multipleTrees = multipleTrees;
    }

    public ReviewResult Answer(ReviewScope scope)
    {
        return _fixture.Result(_multipleTrees);
    }
}