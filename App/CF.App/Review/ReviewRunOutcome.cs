using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// What one run of a review came back with: the push it found, the result with the rule behind each finding, or the problem that
/// stopped it.
/// </summary>
internal sealed record ReviewRunOutcome(PushScopeAnswer Scope, ReviewResult Result, string Problem, Dictionary<Finding, RuleInfo> Rules)
{
    /// <summary>What the index held just before a review of the staged changes ran.</summary>
    public StagedAnswer Staged { get; init; }
}