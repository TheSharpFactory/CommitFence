using System.Threading.Tasks;
using CF.Core.Updates;

namespace CF.Tests;

/// <summary>
/// Keeps the steps an update reports and tells the test when the download is complete.
/// </summary>
internal sealed class DownloadWatcher
{
    private readonly RecordingProgress _steps;
    private readonly TaskCompletionSource _downloaded;

    public DownloadWatcher(RecordingProgress steps, TaskCompletionSource downloaded)
    {
        _steps = steps;
        _downloaded = downloaded;
    }

    public void OnProgress(UpdateProgress value)
    {
        _steps.Report(value);

        if(value.Percent >= 100)
            _downloaded.TrySetResult();
    }
}