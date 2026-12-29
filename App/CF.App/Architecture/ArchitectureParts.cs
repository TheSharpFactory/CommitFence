using CF.App.Rules;
using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// What the Architecture screen is made of: the structure service, the folder that is open and the changes of the settings file.
/// </summary>
internal sealed class ArchitectureParts
{
    public IStructureService Service { get; init; }

    public OpenedFolder Folder { get; init; }

    public ISettingsChangeSource Changes { get; init; }
}