using Avalonia.Controls;
using CF.App.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The line of a file in the main list.
/// </summary>
internal sealed class ResultFileLine
{
    private readonly string _path;

    public ResultFileLine(string path)
    {
        _path = path;
    }

    public bool Matches(Button button)
    {
        var group = button.DataContext as FileGroupViewModel;

        return button.IsEffectivelyVisible && button.Classes.Contains("fileline") && group != null && string.CompareOrdinal(group.Path, _path) == 0;
    }
}