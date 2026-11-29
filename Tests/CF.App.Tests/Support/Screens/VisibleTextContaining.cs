using System;
using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A text that is shown and holds the given fragment.
/// </summary>
internal sealed class VisibleTextContaining
{
    private readonly string _fragment;

    public VisibleTextContaining(string fragment)
    {
        _fragment = fragment;
    }

    public bool Matches(TextBlock block)
    {
        return block.IsEffectivelyVisible && block.Text != null && block.Text.Contains(_fragment, StringComparison.Ordinal);
    }
}