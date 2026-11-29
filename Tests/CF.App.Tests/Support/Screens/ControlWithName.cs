using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control, shown or not, whose Name is the given name.
/// </summary>
internal sealed class ControlWithName
{
    private readonly string _name;

    public ControlWithName(string name)
    {
        _name = name;
    }

    public bool Matches(Control control)
    {
        return string.CompareOrdinal(control.Name, _name) == 0;
    }
}