using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control, shown or not, that carries the given style class.
/// </summary>
internal sealed class ControlWithClass
{
    private readonly string _styleClass;

    public ControlWithClass(string styleClass)
    {
        _styleClass = styleClass;
    }

    public bool Matches(Control control)
    {
        return control.Classes.Contains(_styleClass);
    }
}