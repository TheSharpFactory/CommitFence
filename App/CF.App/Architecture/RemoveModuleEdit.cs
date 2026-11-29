using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// Removes a module.
/// </summary>
internal sealed class RemoveModuleEdit : IArchitectureEdit
{
    private readonly string _name;

    public RemoveModuleEdit(string name)
    {
        _name = name;
    }

    public StructureChange Apply(IStructureService service, string folder)
    {
        return service.RemoveModule(folder, _name);
    }
}