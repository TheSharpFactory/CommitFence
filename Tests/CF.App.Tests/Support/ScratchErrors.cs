using CF.App.Shell;

namespace CF.App.Tests.Support;

/// <summary>
/// A crash log that records in memory and the report that writes to it, which a test gives to the screens it builds, so that no
/// test writes into the data folder of this machine.
/// </summary>
internal sealed class ScratchErrors
{
    public ScratchErrors()
    {
        Log = new RecordingCrashLog();
        Report = new ErrorReport(Log);
    }

    public RecordingCrashLog Log { get; }

    public ErrorReport Report { get; }

    /// <summary>
    /// Everything the crash log holds now; empty when nothing was written.
    /// </summary>
    public string LogText()
    {
        return Log.Text();
    }
}