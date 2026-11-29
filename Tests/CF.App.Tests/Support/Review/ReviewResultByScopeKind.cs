using CF.Core.Changes;
using CF.Core.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The review of a folder gets one result and the review of anything else gets the other.
/// </summary>
internal sealed class ReviewResultByScopeKind
{
    private readonly ReviewResult _folder;
    private readonly ReviewResult _other;

    public ReviewResultByScopeKind(ReviewResult folder, ReviewResult other)
    {
        _folder = folder;
        _other = other;
    }

    public ReviewResult Answer(ReviewScope scope)
    {
        if(scope.Kind == ScopeKind.WholeFolder)
            return _folder;

        return _other;
    }
}