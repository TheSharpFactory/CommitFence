using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// Takes a part away from a module.
/// </summary>
internal sealed class RemovePartEdit : IArchitectureEdit
{
    private readonly string _module;
    private readonly string _part;

    public RemovePartEdit(string module, string part)
    {
        _module = module;
        _part = part;
    }

    public StructureChange Apply(IStructureService service, string folder)
    {
        return service.RemovePart(folder, _module, _part);
    }
}