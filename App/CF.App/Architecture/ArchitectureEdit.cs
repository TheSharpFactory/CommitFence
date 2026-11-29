using System;
using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>One edit to a module, its parts, or a direction it uses.</summary>
internal sealed class ArchitectureEdit
{
    public ArchitectureEditKind Kind { get; init; }

    public string Module { get; init; }

    public string Value { get; init; }

    public bool Allow { get; init; }

    public StructureChange Apply(IStructureService service, string folder)
    {
        switch(Kind)
        {
            case ArchitectureEditKind.Direction:
                return service.SetDirection(folder, Module, Value, Allow);
            case ArchitectureEditKind.AddPart:
                return service.AddPart(folder, Module, Value);
            case ArchitectureEditKind.RemovePart:
                return service.RemovePart(folder, Module, Value);
            case ArchitectureEditKind.Rename:
                return service.RenameModule(folder, Module, Value);
            case ArchitectureEditKind.AddModule:
                return service.AddModule(folder, Module);
            case ArchitectureEditKind.RemoveModule:
                return service.RemoveModule(folder, Module);
            default:
                throw new InvalidOperationException("The architecture edit is unknown.");
        }
    }
}