using CF.Core.Updates;

namespace CF.Tests;

/// <summary>
/// Keeps the steps an update reports and presses Cancel at each of them, as a person would during the download.
/// </summary>
internal sealed class CancellingWatcher
{
    private readonly RecordingProgress _steps;
    private readonly UpdateCancellation _cancellation;

    public CancellingWatcher(RecordingProgress steps, UpdateCancellation cancellation)
    {
        _steps = steps;
        _cancellation = cancellation;
    }

    public void OnProgress(UpdateProgress value)
    {
        _steps.Report(value);
        _cancellation.TryCancel();
    }
}