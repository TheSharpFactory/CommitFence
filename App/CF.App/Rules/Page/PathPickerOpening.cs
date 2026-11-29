using Avalonia.Threading;

namespace CF.App.Rules.Page;

/// <summary>
/// Opens the picker of a path once the page has laid out the path that was just added.
/// </summary>
internal sealed class PathPickerOpening
{
    private readonly PathPieceViewModel _path;

    public PathPickerOpening(PathPieceViewModel path)
    {
        _path = path;
    }

    /// <summary>
    /// Posts the opening to the interface's thread, to run after the layout.
    /// </summary>
    public void Post()
    {
        Dispatcher.UIThread.Post(Run, DispatcherPriority.Loaded);
    }

    private void Run()
    {
        _path.Open();
    }
}