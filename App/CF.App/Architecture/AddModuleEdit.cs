using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// Adds a module with no parts.
/// </summary>
internal sealed class AddModuleEdit : IArchitectureEdit
{
    private readonly string _name;

    public AddModuleEdit(string name)
    {
        _name = name;
    }

    public StructureChange Apply(IStructureService service, string folder)
    {
        return service.AddModule(folder, _name);
    }
}