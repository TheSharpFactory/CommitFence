using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// What the files of a review and their findings are made from: the result, what is known of each finding's rule, the rule whose
/// findings alone are shown, and the kind of review.
/// </summary>
internal sealed class FileGroupsRequest
{
    /// <summary>The result of the review.</summary>
    public ReviewResult Result { get; init; }

    /// <summary>What is known of the rule of each finding of the result.</summary>
    public Dictionary<Finding, RuleInfo> Rules { get; init; }

    /// <summary>The rule whose findings alone are shown; null for all of them.</summary>
    public string OnlyRule { get; init; }

    /// <summary>The kind of review the result is of.</summary>
    public ReviewKind Kind { get; init; }
}