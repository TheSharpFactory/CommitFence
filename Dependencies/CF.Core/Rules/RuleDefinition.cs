using System;
using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.Core.Rules;

/// <summary>
/// A code rule, as a team writes it: for an artifact type, where some conditions hold, require that others hold or
/// forbid it.
/// </summary>
public sealed class RuleDefinition
{
    /// <summary>
    /// The team's own identifier of the rule, such as TEAM010.
    /// </summary>
    public string Id { get; init; }

    /// <summary>
    /// The identifier of the language the rule is for, such as csharp.
    /// </summary>
    public string Language { get; init; }

    /// <summary>
    /// The artifact type the rule is attached to (the for key), such as method.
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
    /// Which artifacts the rule looks at; all of them when empty. Every condition must hold.
    /// </summary>
    public IReadOnlyList<RuleCondition> Where { get; init; }

    /// <summary>
    /// What must hold of those artifacts. Every condition must hold.
    /// </summary>
    public IReadOnlyList<RuleCondition> Require { get; init; }

    /// <summary>
    /// True when no such artifact may exist at all.
    /// </summary>
    public bool Forbid { get; init; }

    /// <summary>
    /// The files the rule applies to, as patterns with * and ** and ?; all files when empty.
    /// </summary>
    public IReadOnlyList<string> Paths { get; init; }

    /// <summary>
    /// The message of a finding, when the team wants other words than the title.
    /// </summary>
    public string Message { get; init; }

    /// <summary>
    /// Why the team has the rule.
    /// </summary>
    public string Why { get; init; }

    /// <summary>
    /// Whether the rule is evaluated in a review. A rule that is off stays in the settings file and is shown, but is
    /// never run.
    /// </summary>
    public bool Enabled { get; init; }

    /// <summary>
    /// The shared rule file this rule comes from, as the repository's <c>extends</c> names it; nothing for a rule the
    /// repository file holds itself. A shared rule is changed in its own file, never from the repository.
    /// </summary>
    public string SharedFrom { get; init; }

    /// <summary>
    /// The same rule with another severity.
    /// </summary>
    /// <param name="severity">The new severity.</param>
    /// <returns>A copy of the rule with the severity replaced.</returns>
    public RuleDefinition WithSeverity(Severity severity)
    {
        return new RuleDefinition
        {
            Id = Id,
            Language = Language,
            ArtifactType = ArtifactType,
            Severity = severity,
            Title = Title,
            Where = Where,
            Require = Require,
            Forbid = Forbid,
            Paths = Paths,
            Message = Message,
            Why = Why,
            Enabled = Enabled,
            SharedFrom = SharedFrom
        };
    }

    /// <summary>
    /// The same rule with no paths, so that it looks at every file: for a caller that judges the paths itself.
    /// </summary>
    /// <returns>A copy of the rule with an empty list of paths.</returns>
    public RuleDefinition WithoutPaths()
    {
        return new RuleDefinition
        {
            Id = Id,
            Language = Language,
            ArtifactType = ArtifactType,
            Severity = Severity,
            Title = Title,
            Where = Where,
            Require = Require,
            Forbid = Forbid,
            Paths = Array.Empty<string>(),
            Message = Message,
            Why = Why,
            Enabled = Enabled,
            SharedFrom = SharedFrom
        };
    }

    /// <summary>
    /// The same rule, marked as coming from a shared rule file.
    /// </summary>
    internal RuleDefinition FromSharedFile(string path)
    {
        return new RuleDefinition
        {
            Id = Id,
            Language = Language,
            ArtifactType = ArtifactType,
            Severity = Severity,
            Title = Title,
            Where = Where,
            Require = Require,
            Forbid = Forbid,
            Paths = Paths,
            Message = Message,
            Why = Why,
            Enabled = Enabled,
            SharedFrom = path
        };
    }

    /// <summary>
    /// The same rule, switched on or off.
    /// </summary>
    /// <param name="enabled">Whether the rule is on.</param>
    /// <returns>A copy of the rule, on or off.</returns>
    public RuleDefinition WithEnabled(bool enabled)
    {
        return new RuleDefinition
        {
            Id = Id,
            Language = Language,
            ArtifactType = ArtifactType,
            Severity = Severity,
            Title = Title,
            Where = Where,
            Require = Require,
            Forbid = Forbid,
            Paths = Paths,
            Message = Message,
            Why = Why,
            Enabled = enabled,
            SharedFrom = SharedFrom
        };
    }
}