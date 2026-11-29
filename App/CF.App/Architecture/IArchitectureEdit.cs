using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// One edit of the architecture, to a module, its parts or a direction it uses: it asks the service for its one change.
/// </summary>
internal interface IArchitectureEdit
{
    StructureChange Apply(IStructureService service, string folder);
}