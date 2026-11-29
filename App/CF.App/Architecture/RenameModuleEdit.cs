using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// Gives a module another name.
/// </summary>
internal sealed class RenameModuleEdit : IArchitectureEdit
{
    private readonly string _module;
    private readonly string _newName;

    public RenameModuleEdit(string module, string newName)
    {
        _module = module;
        _newName = newName;
    }

    public StructureChange Apply(IStructureService service, string folder)
    {
        return service.RenameModule(folder, _module, _newName);
    }
}