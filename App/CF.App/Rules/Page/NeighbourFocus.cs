using Avalonia.Threading;

namespace CF.App.Rules.Page;

/// <summary>
/// Puts the keyboard on the control next to one that was removed. The sentence is rebuilt after a removal, so the neighbour's
/// control is looked for after the page has laid out its new one, once more if it is not there yet, and the title has the keyboard
/// when it is still not.
/// </summary>
internal sealed class NeighbourFocus
{
    private readonly RulePageView _view;
    private readonly ControlRole _role;

    public NeighbourFocus(RulePageView view, ControlRole role)
    {
        _view = view;
        _role = role;
    }

    /// <summary>
    /// Posts the first look to the interface's thread, to run after the layout.
    /// </summary>
    public void Post()
    {
        Dispatcher.UIThread.Post(Run, DispatcherPriority.Loaded);
    }

    private void Run()
    {
        if(_view.TryFocusRole(_role))
            return;

        Dispatcher.UIThread.Post(RunLater, DispatcherPriority.Background);
    }

    private void RunLater()
    {
        if(!_view.TryFocusRole(_role))
            _view.FocusTitle();
    }
}