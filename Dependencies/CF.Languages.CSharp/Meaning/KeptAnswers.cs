using System.IO;
using CF.Core.Ports;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The answers that older versions kept for trees already built, in the product's data folder: a folder for each private
/// copy.
/// </summary>
/// <remarks>
/// Nothing is kept here any more. What older versions left on a person's disk is removed when its private copy is
/// removed.
/// </remarks>
internal sealed class KeptAnswers
{
    private readonly IFileSystem _fileSystem;
    private readonly string _folder;

    public KeptAnswers(IFileSystem fileSystem, IDataFolder dataFolder)
    {
        _fileSystem = fileSystem;
        _folder = ToolchainPaths.Combine(Path.Combine(dataFolder.RootFolder, "csharp"), "answers");
    }

    /// <summary>
    /// Drops the kept facts of every tree that was built in this folder: the private copy that was there is gone.
    /// </summary>
    public void RemoveOf(string treeFolder)
    {
        _fileSystem.DeleteFolder(CopyFolderOf(treeFolder));
    }

    private string CopyFolderOf(string treeFolder)
    {
        return ToolchainPaths.Combine(_folder, HashedName.OfTreeFolder(treeFolder));
    }
}