using Avalonia.Automation;
using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control that is shown and has a given automation name, the name a screen reader says for it.
/// </summary>
internal sealed class VisibleControlNamed
{
    private readonly string _name;

    public VisibleControlNamed(string name)
    {
        _name = name;
    }

    public bool Matches(Control control)
    {
        return control.IsEffectivelyVisible && string.CompareOrdinal(AutomationProperties.GetName(control), _name) == 0;
    }
}