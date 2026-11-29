using Avalonia.Controls;

namespace CF.App.Review;

/// <summary>Returns focus to the action for the verdict that requested it.</summary>
internal sealed class ReviewVerdictFocus
{
    private readonly ReviewView _view;
    private readonly VerdictKind _kind;
    private readonly Button _target;

    public ReviewVerdictFocus(ReviewView view, VerdictKind kind, Button target)
    {
        _view = view;
        _kind = kind;
        _target = target;
    }

    public void Run()
    {
        _view.FocusCheckedAgain(_kind, _target);
    }
}