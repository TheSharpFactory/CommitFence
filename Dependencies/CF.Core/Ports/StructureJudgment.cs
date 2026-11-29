using System;
using System.Collections.Generic;

namespace CF.Core.Ports;

/// <summary>A completed judgment of layer directions, from a review of changes or of a folder.</summary>
public sealed record StructureJudgment
{
    /// <summary>
    /// Creates a structure judgment record.
    /// </summary>
    /// <param name="endedAt">When the review ended.</param>
    /// <param name="folder">The reviewed folder's name, or <c>null</c> for a review of changes.</param>
    /// <param name="breaches">The uses the review found that broke a layer direction.</param>
    public StructureJudgment(DateTimeOffset endedAt, string folder, IReadOnlyList<StructureBreach> breaches)
    {
        EndedAt = endedAt;
        Folder = folder;
        Breaches = breaches;
    }

    /// <summary>When the review ended.</summary>
    public DateTimeOffset EndedAt { get; init; }

    /// <summary>The reviewed folder's name, or <c>null</c> for a review of changes.</summary>
    public string Folder { get; init; }

    /// <summary>The uses the review found that broke a layer direction.</summary>
    public IReadOnlyList<StructureBreach> Breaches { get; init; }
}