using System;
using System.Threading.Tasks;
using CF.Core.Ports;
using CF.Core.Updates;

namespace CF.App.Updates;

/// <summary>
/// Runs one update installation on a background thread and forwards progress reports while the install is active.
/// </summary>
internal sealed class UpdateInstallWork
{
    private readonly IUpdater _updater;
    private readonly ReleaseInfo _release;
    private readonly UpdateCancellation _cancellation;
    private readonly Action<UpdateProgress> _onProgress;
    private readonly Progress<UpdateProgress> _progress;
    private bool _ended;

    public UpdateInstallWork(IUpdater updater, ReleaseInfo release, UpdateCancellation cancellation, Action<UpdateProgress> onProgress)
    {
        _updater = updater;
        _release = release;
        _cancellation = cancellation;
        _onProgress = onProgress;
        _progress = new Progress<UpdateProgress>(ReportProgress);
    }

    public Task RunAsync()
    {
        return _updater.InstallAsync(_release, _progress, _cancellation);
    }

    public void StopReporting()
    {
        _ended = true;
    }

    private void ReportProgress(UpdateProgress report)
    {
        if(!_ended)
            _onProgress(report);
    }
}