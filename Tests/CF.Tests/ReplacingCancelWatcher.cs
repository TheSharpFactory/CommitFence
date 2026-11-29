using System.Collections.Generic;
using CF.Core.Updates;

namespace CF.Tests;

/// <summary>
/// Presses Cancel at the moment an update reports that it is replacing the files, and keeps whether each press was refused.
/// </summary>
internal sealed class ReplacingCancelWatcher
{
    private readonly UpdateCancellation _cancellation;
    private readonly List<bool> _refusedAtReplacing = new List<bool>();

    public ReplacingCancelWatcher(UpdateCancellation cancellation)
    {
        _cancellation = cancellation;
    }

    public IReadOnlyList<bool> RefusedAtReplacing
    {
        get { return _refusedAtReplacing; }
    }

    public void OnProgress(UpdateProgress value)
    {
        if(value.Stage == UpdateStage.Replacing)
            _refusedAtReplacing.Add(!_cancellation.TryCancel());
    }
}