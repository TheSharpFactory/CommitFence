using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control, shown or not, that carries the given style class and whose data is the very object given.
/// </summary>
internal sealed class ControlWithClassShowingData
{
    private readonly string _styleClass;
    private readonly object _data;

    public ControlWithClassShowingData(string styleClass, object data)
    {
        _styleClass = styleClass;
        _data = data;
    }

    public bool Matches(Control control)
    {
        return control.Classes.Contains(_styleClass) && ReferenceEquals(control.DataContext, _data);
    }
}