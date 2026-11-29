using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A control whose data is the very object given, not one equal to it.
/// </summary>
internal sealed class ControlShowingData
{
    private readonly object _data;

    public ControlShowingData(object data)
    {
        _data = data;
    }

    public bool Matches(Control control)
    {
        return ReferenceEquals(control.DataContext, _data);
    }
}