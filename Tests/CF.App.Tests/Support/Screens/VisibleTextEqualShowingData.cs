using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A text that is shown, is exactly the given text, and whose data is the very object given.
/// </summary>
internal sealed class VisibleTextEqualShowingData
{
    private readonly string _text;
    private readonly object _data;

    public VisibleTextEqualShowingData(string text, object data)
    {
        _text = text;
        _data = data;
    }

    public bool Matches(TextBlock block)
    {
        return block.IsEffectivelyVisible && string.CompareOrdinal(block.Text, _text) == 0 && ReferenceEquals(block.DataContext, _data);
    }
}