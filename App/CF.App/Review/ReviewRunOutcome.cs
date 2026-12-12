using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// What one run of a review came back with: the push it found, the result with the rule behind each finding, or the problem that
/// stopped it.
/// </summary>
internal sealed record ReviewRunOutcome
{
    public ReviewRunOutcome(PushScopeAnswer scope, ReviewResult result, string problem, Dictionary<Finding, RuleInfo> rules)
    {
        Scope = scope;
        Result = result;
        Problem = problem;
        Rules = rules;
    }

    public PushScopeAnswer Scope { get; init; }

    public ReviewResult Result { get; init; }

    public string Problem { get; init; }

    public Dictionary<Finding, RuleInfo> Rules { get; init; }

    /// <summary>What the index held just before a review of the staged changes ran.</summary>
    public StagedAnswer Staged { get; init; }

    /// <summary>
    /// The kind of review the run was started for. Its outcome belongs to that kind's state, whichever kind is chosen when it ends.
    /// </summary>
    public ReviewKind Kind { get; init; } = ReviewKind.Push;
}