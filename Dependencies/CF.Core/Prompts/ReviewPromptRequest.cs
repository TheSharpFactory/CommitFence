using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Findings;

namespace CF.Core.Prompts;

/// <summary>
/// What a prompt for a finished review is written from: the findings, how to find the source and the rule each finding
/// was judged with, what the review could not check, and what the review was asked to look at.
/// </summary>
public sealed class ReviewPromptRequest
{
    /// <summary>The findings, in the order the prompt lists them.</summary>
    public IReadOnlyList<Finding> Findings { get; init; }

    /// <summary>The text of a finding's file as the review read it; null when it is not known.</summary>
    public Func<Finding, string> SourceOf { get; init; }

    /// <summary>What is known of the rule of a finding; null when nothing is.</summary>
    public Func<Finding, PromptRule> RuleOf { get; init; }

    /// <summary>Whether the review could not check everything.</summary>
    public bool IsIncomplete { get; init; }

    /// <summary>What the review covered; null when that is not told.</summary>
    public IReadOnlyList<Coverage> Coverage { get; init; }

    /// <summary>
    /// What the review was asked to look at. <see cref="ScopeKind.Unstaged"/> names the unstaged changes of the working
    /// folder in the prompt; every other kind keeps the wording of a review before a push. Null when the review does not
    /// say what it looked at, as for named files or an early result, and is worded as a review before a push.
    /// </summary>
    public required ScopeKind? Scope { get; init; }
}