using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// Review logs in new folders of a data folder.
/// </summary>
internal sealed class FolderLogs : IReviewLogs
{
    private readonly string _root;
    private int _count;

    public FolderLogs(string root)
    {
        _root = root;
    }

    public string CreateFolder(RepositoryLocation repository)
    {
        _count++;
        var folder = Path.Combine(_root, "logs", _count.ToString(System.Globalization.CultureInfo.InvariantCulture));

        Directory.CreateDirectory(folder);
        return folder;
    }
}