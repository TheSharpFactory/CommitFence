using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// The branch on the remote that git would push to, or the reason git would not push at all.
/// </summary>
internal sealed class PushTargetChoice
{
    public PushTargetChoice(BranchUpstream target, string problem)
    {
        Target = target;
        Problem = problem;
    }

    /// <summary>
    /// The remote and the ref on it, or nothing when git would not push.
    /// </summary>
    public BranchUpstream Target { get; }

    /// <summary>
    /// Why git would not push, empty when it would.
    /// </summary>
    public string Problem { get; }
}