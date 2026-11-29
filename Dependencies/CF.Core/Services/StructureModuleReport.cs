using System.Collections.Generic;

namespace CF.Core.Services;

/// <summary>A module with its parts and its incoming and outgoing allowed directions.</summary>
public sealed record StructureModuleReport(string Name, IReadOnlyList<StructurePart> Parts, IReadOnlyList<string> MayUse, IReadOnlyList<string> UsedBy);