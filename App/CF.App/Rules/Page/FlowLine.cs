using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;

namespace CF.App.Rules.Page;

/// <summary>
/// One line of a token flow: its items, and the width and height they take together.
/// </summary>
internal sealed class FlowLine
{
    public List<Control> Items { get; } = new List<Control>();

    public double Width { get; private set; }

    public double Height { get; private set; }

    public void Add(Control item, Size size, double spacing)
    {
        Width += (Items.Count > 0 ? spacing : 0) + size.Width;
        Height = Math.Max(Height, size.Height);
        Items.Add(item);
    }
}