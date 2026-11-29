using System.Collections.Generic;

namespace CF.Core.Services;

/// <summary>A module with its parts and its incoming and outgoing allowed directions.</summary>
public sealed record StructureModuleReport
{
    /// <summary>Creates a structure module report.</summary>
    /// <param name="name">The name of the module.</param>
    /// <param name="parts">The selectors that define the parts of the module.</param>
    /// <param name="mayUse">The names of modules this module may use.</param>
    /// <param name="usedBy">The names of modules allowed to use this module.</param>
    public StructureModuleReport(string name, IReadOnlyList<StructurePart> parts, IReadOnlyList<string> mayUse, IReadOnlyList<string> usedBy)
    {
        Name = name;
        Parts = parts;
        MayUse = mayUse;
        UsedBy = usedBy;
    }

    /// <summary>The name of the module.</summary>
    public string Name { get; init; }

    /// <summary>The selectors that define the parts of the module.</summary>
    public IReadOnlyList<StructurePart> Parts { get; init; }

    /// <summary>The names of modules this module may use.</summary>
    public IReadOnlyList<string> MayUse { get; init; }

    /// <summary>The names of modules allowed to use this module.</summary>
    public IReadOnlyList<string> UsedBy { get; init; }
}