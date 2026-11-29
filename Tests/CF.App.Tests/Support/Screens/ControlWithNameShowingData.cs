using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control, shown or not, whose Name is the given name and whose data is the very object given.
/// </summary>
internal sealed class ControlWithNameShowingData
{
    private readonly string _name;
    private readonly object _data;

    public ControlWithNameShowingData(string name, object data)
    {
        _name = name;
        _data = data;
    }

    public bool Matches(Control control)
    {
        return string.CompareOrdinal(control.Name, _name) == 0 && ReferenceEquals(control.DataContext, _data);
    }
}