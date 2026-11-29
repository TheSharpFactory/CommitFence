using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control that is shown and stands inside the given part of the screen.
/// </summary>
internal sealed class VisibleControlInside
{
    private readonly Visual _ancestor;

    public VisibleControlInside(Visual ancestor)
    {
        _ancestor = ancestor;
    }

    public bool Matches(Control control)
    {
        return control.IsEffectivelyVisible && control.GetVisualAncestors().Contains(_ancestor);
    }
}