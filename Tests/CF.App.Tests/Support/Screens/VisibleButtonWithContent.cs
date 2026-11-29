using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A button that is shown and whose content is the given content.
/// </summary>
internal sealed class VisibleButtonWithContent
{
    private readonly object _content;

    public VisibleButtonWithContent(object content)
    {
        _content = content;
    }

    public bool Matches(Button button)
    {
        return button.IsEffectivelyVisible && Equals(button.Content, _content);
    }
}