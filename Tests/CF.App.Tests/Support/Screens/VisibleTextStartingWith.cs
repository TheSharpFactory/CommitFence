using System;
using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A text that is shown and begins with the given start.
/// </summary>
internal sealed class VisibleTextStartingWith
{
    private readonly string _start;

    public VisibleTextStartingWith(string start)
    {
        _start = start;
    }

    public bool Matches(TextBlock block)
    {
        return block.IsEffectivelyVisible && block.Text != null && block.Text.StartsWith(_start, StringComparison.Ordinal);
    }
}