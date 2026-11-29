using Avalonia.Controls;

namespace CF.App.Shell;

/// <summary>
/// Moves keyboard focus to the rail when a screen change hides the control that held focus.
/// </summary>
internal sealed class FocusRestoreWork
{
    private readonly MainWindow _window;
    private readonly Control _focused;

    public FocusRestoreWork(MainWindow window, Control focused)
    {
        _window = window;
        _focused = focused;
    }

    public void Run()
    {
        _window.RestoreFocusAfterScreenChange(_focused);
    }
}