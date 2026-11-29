using Avalonia.Controls;

namespace CF.App.Shell;

/// <summary>
/// Opens a control's tooltip once its focus delay ends, if the control still has focus.
/// </summary>
internal sealed class ToolTipFocusOpen
{
    private readonly Control _control;

    public ToolTipFocusOpen(Control control)
    {
        _control = control;
    }

    public void Run()
    {
        if(_control.IsEffectivelyVisible && (_control.IsFocused || ToolTipBehavior.GetRowFocus(_control)))
            ToolTip.SetIsOpen(_control, true);
    }
}