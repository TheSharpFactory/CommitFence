using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A text that is shown and is exactly the given text.
/// </summary>
internal sealed class VisibleTextEqual
{
    private readonly string _text;

    public VisibleTextEqual(string text)
    {
        _text = text;
    }

    public bool Matches(TextBlock block)
    {
        return block.IsEffectivelyVisible && string.CompareOrdinal(block.Text, _text) == 0;
    }
}