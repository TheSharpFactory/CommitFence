using System;
using CF.App.Shell;

namespace CF.App.Tests.Support;

/// <summary>
/// A crash log that records in memory, put in force for the screens while the test runs and taken away when it ends, so that no
/// test writes into the data folder of this machine.
/// </summary>
internal sealed class ScratchErrors : IDisposable
{
    private readonly ErrorReport _before = UnexpectedErrors.Report;

    public ScratchErrors()
    {
        Log = new RecordingCrashLog();
        Report = new ErrorReport(Log);
        UnexpectedErrors.Report = Report;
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

    public void Dispose()
    {
        UnexpectedErrors.Report = _before;
    }
}