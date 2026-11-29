using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// Allows or forbids one module to use another.
/// </summary>
internal sealed class SetDirectionEdit : IArchitectureEdit
{
    private readonly string _from;
    private readonly string _to;
    private readonly bool _allowed;

    public SetDirectionEdit(string from, string to, bool allowed)
    {
        _from = from;
        _to = to;
        _allowed = allowed;
    }

    public StructureChange Apply(IStructureService service, string folder)
    {
        return service.SetDirection(folder, _from, _to, _allowed);
    }
}