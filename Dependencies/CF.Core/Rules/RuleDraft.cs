using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.Core.Rules;

/// <summary>
/// A new rule as a person gives it. Nothing is checked until the service adds it.
/// </summary>
public sealed class RuleDraft
{
    /// <summary>
    /// The identifier of the rule.
    /// </summary>
    public string Id { get; init; }

    /// <summary>
    /// The language identifier, or nothing for the only language there is.
    /// </summary>
    public string Language { get; init; }

    /// <summary>
    /// The artifact type the rule is for.
    /// </summary>
    public string ArtifactType { get; init; }

    /// <summary>
    /// Whether a break blocks the push or only warns.
    /// </summary>
    public Severity Severity { get; init; }

    /// <summary>
    /// What the rule says, in a line.
    /// </summary>
    public string Title { get; init; }

    /// <summary>
    /// Which artifacts the rule looks at.
    /// </summary>
    public IReadOnlyList<ConditionDraft> Where { get; init; }

    /// <summary>
    /// What must hold of them.
    /// </summary>
    public IReadOnlyList<ConditionDraft> Require { get; init; }

    /// <summary>
    /// True when no such artifact may exist.
    /// </summary>
    public bool Forbid { get; init; }

    /// <summary>
    /// The files the rule applies to; all files when empty.
    /// </summary>
    public IReadOnlyList<string> Paths { get; init; }

    /// <summary>
    /// The message of a finding, or nothing to use the title.
    /// </summary>
    public string Message { get; init; }

    /// <summary>
    /// Why the team has the rule, or nothing.
    /// </summary>
    public string Why { get; init; }

    /// <summary>
    /// Whether the new rule is on. A new rule is on; a copy of a rule that is off stays off.
    /// </summary>
    public bool Enabled { get; init; } = true;
}