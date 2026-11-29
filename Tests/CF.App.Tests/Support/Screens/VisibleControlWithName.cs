using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control that is shown and whose Name is the given name.
/// </summary>
internal sealed class VisibleControlWithName
{
    private readonly string _name;

    public VisibleControlWithName(string name)
    {
        _name = name;
    }

    public bool Matches(Control control)
    {
        return control.IsEffectivelyVisible && string.CompareOrdinal(control.Name, _name) == 0;
    }
}