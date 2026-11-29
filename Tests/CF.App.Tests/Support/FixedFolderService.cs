using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>
/// An opened folder that is the one answer of the folder service, whatever folder it is asked to open.
/// </summary>
internal sealed class FixedFolderService : IFolderService
{
    private readonly OpenedFolder _folder;

    public FixedFolderService(OpenedFolder folder)
    {
        _folder = folder;
    }

    public OpenedFolder Open(string folder)
    {
        return _folder;
    }
}