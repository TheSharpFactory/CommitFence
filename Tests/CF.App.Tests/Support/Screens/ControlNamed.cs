using Avalonia.Automation;
using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control, shown or not, that has a given automation name, the name a screen reader says for it.
/// </summary>
internal sealed class ControlNamed
{
    private readonly string _name;

    public ControlNamed(string name)
    {
        _name = name;
    }

    public bool Matches(Control control)
    {
        return string.CompareOrdinal(AutomationProperties.GetName(control), _name) == 0;
    }
}