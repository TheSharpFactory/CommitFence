using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control that is shown and carries the given style class.
/// </summary>
internal sealed class VisibleControlWithClass
{
    private readonly string _styleClass;

    public VisibleControlWithClass(string styleClass)
    {
        _styleClass = styleClass;
    }

    public bool Matches(Control control)
    {
        return control.Classes.Contains(_styleClass) && control.IsEffectivelyVisible;
    }
}