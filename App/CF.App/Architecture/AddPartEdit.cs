using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// Adds a part, a kind and a pattern, to a module.
/// </summary>
internal sealed class AddPartEdit : IArchitectureEdit
{
    private readonly string _module;
    private readonly string _part;

    public AddPartEdit(string module, string part)
    {
        _module = module;
        _part = part;
    }

    public StructureChange Apply(IStructureService service, string folder)
    {
        return service.AddPart(folder, _module, _part);
    }
}