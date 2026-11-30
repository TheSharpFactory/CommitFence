using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CF.Core.Ports;

/// <summary>
/// The facts kept from a completed review of a push: one line of the history of reviews. Every value is written and
/// must be read back; a line that lacks one is not read.
/// </summary>
public sealed class ReviewRecord
{
    /// <summary>The format this version writes.</summary>
    public static int CurrentFormat { get; } = 1;

    /// <summary>The format of the line; <see cref="CurrentFormat"/> for a line this version writes.</summary>
    [JsonRequired]
    public int Format { get; init; }

    /// <summary>When the review ended, in universal time.</summary>
    [JsonRequired]
    public DateTimeOffset EndedAt { get; init; }

    /// <summary>What started the review.</summary>
    [JsonRequired]
    public ReviewSource Source { get; init; }

    /// <summary>How the review ended.</summary>
    [JsonRequired]
    public RecordedReviewOutcome Outcome { get; init; }

    /// <summary>How long the review took, in milliseconds.</summary>
    [JsonRequired]
    public long DurationMilliseconds { get; init; }

    /// <summary>Whether the review was not asked quick. A record made before no review built the code says whether a build ran.</summary>
    [JsonRequired]
    public bool Full { get; init; }

    /// <summary>How many files were reviewed.</summary>
    [JsonRequired]
    public int FilesReviewed { get; init; }

    /// <summary>How many findings each rule made; empty when there were none, never null.</summary>
    [JsonRequired]
    public IReadOnlyList<RecordedRuleCount> Findings { get; init; }
}