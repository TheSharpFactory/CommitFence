using System.Collections.Generic;

namespace CF.Core.Services;

/// <summary>The lists written in settings. An absent list is null and a present list can be empty.</summary>
public sealed record StructureDirectionLists(IReadOnlyList<StructureDirection> Allow, IReadOnlyList<StructureDirection> Forbid);