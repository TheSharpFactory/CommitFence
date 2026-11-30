using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Core.Services;

/// <summary>
/// What reading the meaning of a sample came to: the artifacts with their meaning, or why the rule cannot be tried.
/// </summary>
internal sealed class MeaningTrialAnswer
{
    public IReadOnlyList<Artifact> Artifacts { get; init; }

    public string Reason { get; init; }
}