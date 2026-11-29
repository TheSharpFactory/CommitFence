using CF.Core.Services;

namespace CF.App.Settings;

/// <summary>
/// The strictness report read on a background thread, or the formatted error if reading failed.
/// </summary>
internal sealed class StrictnessReadResult
{
    public StrictnessReadResult(StrictnessReport report, string error)
    {
        Report = report;
        Error = error;
    }

    public StrictnessReport Report { get; }

    public string Error { get; }
}