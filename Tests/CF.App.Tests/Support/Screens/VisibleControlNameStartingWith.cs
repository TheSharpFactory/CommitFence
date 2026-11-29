using System;
using Avalonia.Automation;
using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control that is shown and whose automation name, the name a screen reader says for it, begins with the given start.
/// </summary>
internal sealed class VisibleControlNameStartingWith
{
    private readonly string _start;

    public VisibleControlNameStartingWith(string start)
    {
        _start = start;
    }

    public bool Matches(Control control)
    {
        if(!control.IsEffectivelyVisible)
            return false;

        var name = AutomationProperties.GetName(control);

        return name != null && name.StartsWith(_start, StringComparison.Ordinal);
    }
}