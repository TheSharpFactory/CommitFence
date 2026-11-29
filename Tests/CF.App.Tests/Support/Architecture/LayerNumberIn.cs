using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace CF.App.Tests.Support.Architecture;

/// <summary>
/// A text inside the given diagram, shown or not, made only of digits: the number of a layer.
/// </summary>
internal sealed class LayerNumberIn
{
    private readonly Visual _diagram;

    public LayerNumberIn(Visual diagram)
    {
        _diagram = diagram;
    }

    public bool Matches(TextBlock block)
    {
        return block.GetVisualAncestors().Contains(_diagram) && IsDigitsOnly(block.Text);
    }

    private static bool IsDigitsOnly(string text)
    {
        if(text == null)
            return false;

        foreach(var character in text)
        {
            if(!char.IsDigit(character))
                return false;
        }

        return true;
    }
}