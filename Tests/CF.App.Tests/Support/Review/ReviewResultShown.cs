using CF.App.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The condition a test waits for after it runs a review: the result is shown and the screen is not busy any more.
/// </summary>
internal sealed class ReviewResultShown
{
    private readonly ReviewViewModel _model;

    public ReviewResultShown(ReviewViewModel model)
    {
        _model = model;
    }

    public bool IsMet()
    {
        return _model.HasResult && !_model.IsBusy;
    }
}