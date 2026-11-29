using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CF.Core.Ports;

/// <summary>The facts kept from a completed review of a push.</summary>
public sealed record ReviewRecord(
    [property: JsonRequired] int Format,
    [property: JsonRequired] DateTimeOffset EndedAt,
    [property: JsonRequired] ReviewSource Source,
    [property: JsonRequired] RecordedReviewOutcome Outcome,
    [property: JsonRequired] long DurationMilliseconds,
    [property: JsonRequired] bool Full,
    [property: JsonRequired] int FilesReviewed,
    [property: JsonRequired] IReadOnlyList<RecordedRuleCount> Findings)
{
    /// <summary>The format this version writes.</summary>
    public const int CurrentFormat = 1;
}