using System.Threading.Tasks;
using Avalonia.Threading;

namespace CF.App.Shell;

/// <summary>
/// The handlers of last resort while the window is open. An error nobody expected on the interface's thread, or in a background
/// task nobody waited for, is written to the crash log and shown as a notice; the window is not closed.
/// </summary>
internal sealed class ErrorGuard
{
    private readonly ErrorReport _report;
    private readonly ErrorNoticeViewModel _notice;

    public ErrorGuard(ErrorReport report, ErrorNoticeViewModel notice)
    {
        _report = report;
        _notice = notice;
    }

    /// <summary>
    /// Starts handling: the interface thread's unhandled errors and the background tasks' unobserved errors.
    /// </summary>
    public void Install()
    {
        Dispatcher.UIThread.UnhandledException += OnInterfaceError;
        TaskScheduler.UnobservedTaskException += OnUnobservedTask;
    }

    /// <summary>
    /// Stops handling what Install started.
    /// </summary>
    public void Uninstall()
    {
        Dispatcher.UIThread.UnhandledException -= OnInterfaceError;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTask;
    }

    /// <summary>
    /// An error that nobody handled on the interface's thread: written to the log, shown, and marked as handled so that the
    /// program goes on.
    /// </summary>
    /// <param name="sender">The dispatcher that raised it.</param>
    /// <param name="e">The error, and the flag that says it was handled.</param>
    public void OnInterfaceError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var text = _report.Record(e.Exception, "Something unexpected went wrong.");

        _notice.Show(text);
        e.Handled = true;
    }

    /// <summary>
    /// An error in a background task that nobody waited for: written to the log, marked as observed, and shown on the interface's
    /// thread.
    /// </summary>
    /// <param name="sender">The task that failed.</param>
    /// <param name="e">The error, and the way to say it was observed.</param>
    public void OnUnobservedTask(object sender, UnobservedTaskExceptionEventArgs e)
    {
        var text = _report.Record(e.Exception, "Something unexpected went wrong in the background.");
        var work = new NoticeWork(_notice, text);

        e.SetObserved();
        Dispatcher.UIThread.Post(work.Run);
    }
}