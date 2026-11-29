using Avalonia.Controls;
using Avalonia.Input;

namespace CF.App.Rules;

/// <summary>
/// Puts the keyboard on a control as Tab would.
/// </summary>
internal sealed class TabFocus
{
    private readonly Control _control;

    public TabFocus(Control control)
    {
        _control = control;
    }

    /// <summary>
    /// Gives the control the keyboard.
    /// </summary>
    public void Run()
    {
        _control.Focus(NavigationMethod.Tab);
    }
}