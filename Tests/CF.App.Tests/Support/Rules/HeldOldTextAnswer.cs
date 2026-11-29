using System.Collections.Concurrent;
using System.Threading;
using CF.App.Rules;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// A try of the rule that notes every code it is asked about, and holds its answer for the old text until the test lets it go:
/// the old text breaks the rule once, any other code follows it twice.
/// </summary>
internal sealed class HeldOldTextAnswer
{
    private readonly ManualResetEventSlim _gate;
    private readonly ManualResetEventSlim _oldTextStarted;
    private readonly SourceSpan _span;

    public HeldOldTextAnswer(ManualResetEventSlim gate, ManualResetEventSlim oldTextStarted, SourceSpan span)
    {
        _gate = gate;
        _oldTextStarted = oldTextStarted;
        _span = span;
    }

    private static string OldText { get; } = "old text";

    /// <summary>
    /// The codes asked about, in the order they were asked.
    /// </summary>
    public ConcurrentQueue<string> Asked { get; } = new ConcurrentQueue<string>();

    public TryAnswer Answer(string code)
    {
        Asked.Enqueue(code);

        if(string.CompareOrdinal(code, OldText) != 0)
        {
            return TryAnswer.Of(new RuleTryResult
            {
                Status = TryStatus.Tried,
                Verdicts = new ArtifactVerdict[] { new ArtifactVerdict(TryOutcome.FollowsIt, _span, string.Empty), new ArtifactVerdict(TryOutcome.FollowsIt, _span, string.Empty) },
                Reason = string.Empty
            });
        }

        _oldTextStarted.Set();
        _gate.Wait();
        return TryAnswer.Of(new RuleTryResult
        {
            Status = TryStatus.Tried,
            Verdicts = new ArtifactVerdict[] { new ArtifactVerdict(TryOutcome.BreaksIt, _span, string.Empty) },
            Reason = string.Empty
        });
    }
}