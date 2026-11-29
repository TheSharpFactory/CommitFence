using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace CF.App.Tests.Support.Architecture;

/// <summary>
/// The texts inside a control, in the order they are drawn, shown or not; a text with nothing in it is empty.
/// </summary>
internal static class TextsWithin
{
    public static List<string> Of(Control control)
    {
        var texts = new List<string>();

        foreach(var visual in control.GetVisualDescendants())
        {
            if(visual is TextBlock block)
                texts.Add(block.Text == null ? string.Empty : block.Text);
        }

        return texts;
    }
}