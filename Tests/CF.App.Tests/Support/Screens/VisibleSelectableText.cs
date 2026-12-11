using System;
using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

internal sealed class VisibleSelectableText
{
    private readonly string _text;

    public VisibleSelectableText(string text)
    {
        _text = text;
    }

    public bool Matches(SelectableTextBlock block)
    {
        return block.IsEffectivelyVisible && string.Equals(block.Text, _text, StringComparison.Ordinal);
    }
}