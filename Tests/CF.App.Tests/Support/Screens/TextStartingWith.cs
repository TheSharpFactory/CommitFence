using System;
using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A text, shown or not, that begins with the given start.
/// </summary>
internal sealed class TextStartingWith
{
    private readonly string _start;

    public TextStartingWith(string start)
    {
        _start = start;
    }

    public bool Matches(TextBlock block)
    {
        return block.Text != null && block.Text.StartsWith(_start, StringComparison.Ordinal);
    }
}