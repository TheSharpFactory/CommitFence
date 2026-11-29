using CF.App.Updates;
using CF.Composition;
using CF.Core.Services;

namespace CF.App.Settings;

/// <summary>
/// What the Settings screen is made of: the services, the folder that is open, the updates, the folder the program is installed
/// in, and whether motion follows the system.
/// </summary>
internal sealed class SettingsParts
{
    public CommitFenceServices Services { get; init; }

    public OpenedFolder Folder { get; init; }

    public UpdatesViewModel Updates { get; init; }

    public string InstallFolder { get; init; }

    public bool? FollowsSystemMotion { get; init; }
}