using System;
using Avalonia.Controls;
using Avalonia.Threading;

namespace CF.App.Shell;

/// <summary>
/// Tracks the focused and open tooltip controls for one top-level window.
/// </summary>
internal sealed class TipState
{
    private IDisposable _wait;
    private Control _focused;

    public Control Open { get; set; }

    public void Focus(Control control)
    {
        var open = new ToolTipFocusOpen(control);

        if(_wait != null)
            _wait.Dispose();

        _focused = control;
        _wait = DispatcherTimer.RunOnce(open.Run, TimeSpan.FromMilliseconds(ToolTip.GetShowDelay(control)));
    }

    public void Blur(Control control)
    {
        if(ReferenceEquals(control, _focused))
        {
            if(_wait != null)
                _wait.Dispose();

            _focused = null;
            ToolTip.SetIsOpen(control, false);
        }
    }

    public bool Dismiss()
    {
        if(_wait != null)
            _wait.Dispose();

        _focused = null;
        if(Open == null || !ToolTip.GetIsOpen(Open))
            return false;

        ToolTip.SetIsOpen(Open, false);
        Open = null;
        return true;
    }
}