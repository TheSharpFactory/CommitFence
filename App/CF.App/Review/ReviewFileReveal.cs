namespace CF.App.Review;

/// <summary>Reveals a file when the review list has loaded its rows.</summary>
internal sealed class ReviewFileReveal
{
    private readonly ReviewView _view;
    private readonly FileGroupViewModel _group;

    public ReviewFileReveal(ReviewView view, FileGroupViewModel group)
    {
        _view = view;
        _group = group;
    }

    public void Run()
    {
        _view.BringToTop(_group);
    }
}