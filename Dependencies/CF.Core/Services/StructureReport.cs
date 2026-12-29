using System.Collections.Generic;

namespace CF.Core.Services;

/// <summary>The modules and layer directions of the current structure settings.</summary>
public sealed record StructureReport
{
    /// <summary>Creates a structure report.</summary>
    /// <param name="modules">The modules described by the current settings.</param>
    /// <param name="directions">The explicitly configured direction lists.</param>
    /// <param name="allowedDirections">The effective allowed directions.</param>
    public StructureReport(IReadOnlyList<StructureModuleReport> modules, StructureDirectionLists directions, IReadOnlyList<StructureDirection> allowedDirections)
    {
        Modules = modules;
        Directions = directions;
        AllowedDirections = allowedDirections;
    }

    /// <summary>The modules described by the current settings.</summary>
    public IReadOnlyList<StructureModuleReport> Modules { get; init; }

    /// <summary>The explicitly configured direction lists.</summary>
    public StructureDirectionLists Directions { get; init; }

    /// <summary>The effective allowed directions.</summary>
    public IReadOnlyList<StructureDirection> AllowedDirections { get; init; }

    /// <summary>The number of modules and allowed directions.</summary>
    public string CountSentence
    {
        get
        {
            var modules = $"{Modules.Count} {(Modules.Count == 1 ? "module" : "modules")}";

            return HasNoDirectionLists() ? modules + ", no directions set: every use is allowed" :
                $"{modules}, {AllowedDirections.Count} allowed {(AllowedDirections.Count == 1 ? "direction" : "directions")}";
        }
    }

    private bool HasNoDirectionLists()
    {
        return Directions != null && Directions.Allow == null && Directions.Forbid == null;
    }
}