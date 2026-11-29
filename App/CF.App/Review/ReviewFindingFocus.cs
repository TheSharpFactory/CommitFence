namespace CF.App.Review;

/// <summary>Focuses a finding after the review list has loaded its rows.</summary>
internal sealed class ReviewFindingFocus
{
    private readonly ReviewView _view;
    private readonly FindingViewModel _finding;

    public ReviewFindingFocus(ReviewView view, FindingViewModel finding)
    {
        _view = view;
        _finding = finding;
    }

    public void Run()
    {
        _view.FocusFinding(_finding);
    }
}