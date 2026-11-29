using Avalonia.Threading;

namespace CF.App.Rules.Page;

/// <summary>
/// Puts the keyboard on the field of a value row of the comparison panel once the panel has laid the row out.
/// </summary>
internal sealed class ValueRowFocus
{
    private readonly ComparisonPanel _panel;
    private readonly ValueRowViewModel _row;

    public ValueRowFocus(ComparisonPanel panel, ValueRowViewModel row)
    {
        _panel = panel;
        _row = row;
    }

    /// <summary>
    /// Posts the focus to the interface's thread, to run after the layout.
    /// </summary>
    public void Post()
    {
        Dispatcher.UIThread.Post(Run, DispatcherPriority.Loaded);
    }

    private void Run()
    {
        _panel.FocusRow(_row);
    }
}