using System.Diagnostics;

namespace CF.App.Tests.Support.Updates;

/// <summary>
/// The restart of the app after an update: it keeps the process it was asked to start and answers whether the app could start
/// itself again, as the test says.
/// </summary>
internal sealed class RecordedRestart
{
    private readonly bool _starts;

    public RecordedRestart(bool starts)
    {
        _starts = starts;
    }

    /// <summary>
    /// The process the app was asked to start, or null when it was not asked to.
    /// </summary>
    public ProcessStartInfo Started { get; private set; }

    /// <summary>
    /// Asks to start the app again.
    /// </summary>
    /// <param name="info">How the app is to be started.</param>
    /// <returns>Whether the app could start itself again.</returns>
    public bool Start(ProcessStartInfo info)
    {
        Started = info;

        return _starts;
    }
}