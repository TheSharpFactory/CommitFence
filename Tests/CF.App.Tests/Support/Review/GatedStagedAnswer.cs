using System.Threading;
using System.Threading.Tasks;
using CF.Core.Changes;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The staged changes the Review screen finds once the test lets the lookups go: until then each lookup waits on the thread that runs
/// it, and a test can wait until it has begun.
/// </summary>
internal sealed class GatedStagedAnswer
{
    private readonly ManualResetEventSlim _release;
    private readonly StagedAnswer _answer;
    private readonly TaskCompletionSource _entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public GatedStagedAnswer(ManualResetEventSlim release, StagedAnswer answer)
    {
        _release = release;
        _answer = answer;
    }

    /// <summary>
    /// Completes when the first lookup has begun.
    /// </summary>
    public Task Entered
    {
        get { return _entered.Task; }
    }

    public StagedAnswer Answer(string folder)
    {
        _entered.TrySetResult();
        _release.Wait();

        return _answer;
    }
}