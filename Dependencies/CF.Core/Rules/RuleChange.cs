using System.Collections.Generic;

namespace CF.Core.Rules;

/// <summary>
/// What to change in an existing rule. A part that is nothing stays as it is. An empty list, or an empty text for the
/// message and the reason, removes that part of the rule.
/// </summary>
public sealed class RuleChange
{
    /// <summary>
    /// The new title, or nothing.
    /// </summary>
    public string Title { get; init; }

    /// <summary>
    /// The new artifact type, or nothing.
    /// </summary>
    public string ArtifactType { get; init; }

    /// <summary>
    /// The new where conditions, replacing the old ones, or nothing.
    /// </summary>
    public IReadOnlyList<ConditionDraft> Where { get; init; }

    /// <summary>
    /// The new require conditions, replacing the old ones, or nothing.
    /// </summary>
    public IReadOnlyList<ConditionDraft> Require { get; init; }

    /// <summary>
    /// True to forbid, false to require, nothing to keep what the rule does.
    /// </summary>
    public bool? Forbid { get; init; }

    /// <summary>
    /// The new paths, replacing the old ones, or nothing.
    /// </summary>
    public IReadOnlyList<string> Paths { get; init; }

    /// <summary>
    /// The new message, an empty text to remove it, or nothing.
    /// </summary>
    public string Message { get; init; }

    /// <summary>
    /// The new reason, an empty text to remove it, or nothing.
    /// </summary>
    public string Why { get; init; }
}