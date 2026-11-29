using System;
using Avalonia.Controls;
using Avalonia.Input;

namespace CF.App.Dashboard;

/// <summary>
/// Focuses the selected row of a dashboard rule list after it expands.
/// </summary>
internal sealed class DashboardListFocusWork
{
    private readonly ListBox _list;

    public DashboardListFocusWork(ListBox list)
    {
        _list = list;
    }

    public void Run()
    {
        _list.SelectedIndex = Math.Max(0, _list.SelectedIndex);
        var container = _list.ContainerFromIndex(_list.SelectedIndex);
        var target = container != null ? container : _list;

        target.Focus(NavigationMethod.Tab);
    }
}