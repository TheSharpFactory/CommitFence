using CF.App.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The condition a test waits for after it chooses the staged changes: the page shows that they are ready to review.
/// </summary>
internal sealed class StagedVerdictReady
{
    private readonly ReviewViewModel _model;

    public StagedVerdictReady(ReviewViewModel model)
    {
        _model = model;
    }

    public bool IsMet()
    {
        return _model.Verdict.Kind == VerdictKind.StagedReady;
    }
}