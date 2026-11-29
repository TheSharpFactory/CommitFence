using Avalonia.Controls;

namespace CF.App.Tests.Support.Architecture;

/// <summary>
/// A button that is shown and has, among the texts inside it, one that is exactly the given text.
/// </summary>
internal sealed class VisibleButtonHoldingText
{
    private readonly string _text;

    public VisibleButtonHoldingText(string text)
    {
        _text = text;
    }

    public bool Matches(Button button)
    {
        return button.IsEffectivelyVisible && TextsWithin.Of(button).Contains(_text);
    }
}