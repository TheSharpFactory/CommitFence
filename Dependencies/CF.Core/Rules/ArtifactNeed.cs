using System.Collections.Generic;

namespace CF.Core.Rules;

/// <summary>
/// What an artifact that breaks a rule needs made true: whether the rule forbids it, and the conditions concerned.
/// </summary>
public sealed class ArtifactNeed
{
    /// <summary>
    /// Creates what an artifact needs.
    /// </summary>
    /// <param name="forbids">Whether the rule forbids the artifact.</param>
    /// <param name="conditions">The conditions concerned.</param>
    public ArtifactNeed(bool forbids, IReadOnlyList<RuleCondition> conditions)
    {
        Forbids = forbids;
        Conditions = conditions;
    }

    /// <summary>
    /// Whether the rule forbids the artifact: one of the conditions has to stop holding. When false, the rule requires,
    /// and every condition has to start holding.
    /// </summary>
    public bool Forbids { get; }

    /// <summary>
    /// For a rule that requires: every <c>require</c> condition that fails, not only the first. For a rule that
    /// forbids: its <c>where</c> conditions, which all hold.
    /// </summary>
    public IReadOnlyList<RuleCondition> Conditions { get; }
}