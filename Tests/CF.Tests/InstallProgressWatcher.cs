using System.Collections.Generic;
using System.Threading.Tasks;
using CF.Core.Updates;

namespace CF.Tests;

/// <summary>
/// Observes update progress reports during installation tests to signal download completion or trigger cancellation.
/// </summary>
internal sealed class InstallProgressWatcher
{
    private readonly RecordingProgress _steps;
    private readonly TaskCompletionSource _downloaded;
    private readonly UpdateCancellation _cancellation;
    private readonly bool _cancelOnProgress;
    private readonly List<bool> _refusedAtReplacing;

    public InstallProgressWatcher(RecordingProgress steps, TaskCompletionSource downloaded, UpdateCancellation cancellation, bool cancelOnProgress)
    {
        _steps = steps;
        _downloaded = downloaded;
        _cancellation = cancellation;
        _cancelOnProgress = cancelOnProgress;
        _refusedAtReplacing = new List<bool>();
    }

    public IReadOnlyList<bool> RefusedAtReplacing
    {
        get { return _refusedAtReplacing; }
    }

    public void OnProgress(UpdateProgress value)
    {
        if(_steps != null)
            _steps.Report(value);

        if(_downloaded != null && value.Percent >= 100)
            _downloaded.TrySetResult();

        if(_cancellation != null && _cancelOnProgress)
        {
            _cancellation.TryCancel();
            return;
        }

        if(_cancellation != null && value.Stage == UpdateStage.Replacing)
            _refusedAtReplacing.Add(!_cancellation.TryCancel());
    }
}