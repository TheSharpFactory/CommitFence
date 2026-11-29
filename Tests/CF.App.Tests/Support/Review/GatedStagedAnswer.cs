using System.Threading;
using CF.Core.Changes;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The staged changes the Review screen finds once the test lets the lookup go: until then the lookup waits on the thread that runs it.
/// </summary>
internal sealed class GatedStagedAnswer
{
    private readonly ManualResetEventSlim _release;
    private readonly StagedAnswer _answer;

    public GatedStagedAnswer(ManualResetEventSlim release, StagedAnswer answer)
    {
        _release = release;
        _answer = answer;
    }

    public StagedAnswer Answer(string folder)
    {
        _release.Wait();
        return _answer;
    }
}