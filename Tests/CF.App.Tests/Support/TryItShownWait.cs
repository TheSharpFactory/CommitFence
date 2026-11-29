using System.Threading.Tasks;
using CF.App.Rules.Page;

namespace CF.App.Tests.Support;

/// <summary>
/// Waits for the next time Try it shows an answer, and stops listening once it has.
/// </summary>
internal sealed class TryItShownWait
{
    private readonly TryItViewModel _tryIt;
    private readonly TaskCompletionSource _done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public TryItShownWait(TryItViewModel tryIt)
    {
        _tryIt = tryIt;
    }

    /// <summary>
    /// Starts listening to Try it.
    /// </summary>
    /// <returns>A task that completes when Try it shows an answer.</returns>
    public Task Start()
    {
        _tryIt.Shown += OnShown;

        return _done.Task;
    }

    private void OnShown()
    {
        _tryIt.Shown -= OnShown;
        _done.TrySetResult();
    }
}