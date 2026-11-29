using System.Collections.Generic;

namespace CF.Core.Services;

/// <summary>The lists written in settings. An absent list is null and a present list can be empty.</summary>
public sealed record StructureDirectionLists
{
    /// <summary>Creates a structure direction lists.</summary>
    /// <param name="allow">The explicit allow list, or null if omitted.</param>
    /// <param name="forbid">The explicit forbid list, or null if omitted.</param>
    public StructureDirectionLists(IReadOnlyList<StructureDirection> allow, IReadOnlyList<StructureDirection> forbid)
    {
        Allow = allow;
        Forbid = forbid;
    }

    /// <summary>The explicit allow list, or null if omitted.</summary>
    public IReadOnlyList<StructureDirection> Allow { get; init; }

    /// <summary>The explicit forbid list, or null if omitted.</summary>
    public IReadOnlyList<StructureDirection> Forbid { get; init; }
}