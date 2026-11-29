using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control that is shown and whose data is the very object given.
/// </summary>
internal sealed class VisibleControlShowingData
{
    private readonly object _data;

    public VisibleControlShowingData(object data)
    {
        _data = data;
    }

    public bool Matches(Control control)
    {
        return control.IsEffectivelyVisible && ReferenceEquals(control.DataContext, _data);
    }
}