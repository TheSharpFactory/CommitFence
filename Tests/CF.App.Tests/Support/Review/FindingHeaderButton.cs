using Avalonia.Controls;
using CF.App.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The header button of one finding: the button whose data is that finding and that carries the class of finding headers.
/// </summary>
internal sealed class FindingHeaderButton
{
    private readonly FindingViewModel _finding;

    public FindingHeaderButton(FindingViewModel finding)
    {
        _finding = finding;
    }

    public bool Matches(Button button)
    {
        return ReferenceEquals(button.DataContext, _finding) && button.Classes.Contains("findinghead");
    }
}