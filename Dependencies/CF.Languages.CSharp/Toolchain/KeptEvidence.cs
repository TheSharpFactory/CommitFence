using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The compiler logs that older versions kept in the product's data folder, one folder for each repository.
/// </summary>
/// <remarks>
/// Nothing is kept here any more. Each entry an older version left is two files, named by the hash of its part: the log,
/// and a small file with its key. They are removed when their private copy is removed.
/// </remarks>
internal sealed class KeptEvidence
{
    private static string LogExtension { get; } = ".sarif";
    private static string KeyExtension { get; } = ".key.json";

    private readonly IFileSystem _fileSystem;
    private readonly string _folder;

    public KeptEvidence(IFileSystem fileSystem, IDataFolder dataFolder, string treeFolder)
    {
        _fileSystem = fileSystem;
        _folder = ToolchainPaths.Combine(Path.Combine(dataFolder.RootFolder, "csharp", "evidence"), HashedName.OfTreeFolder(treeFolder));
    }

    /// <summary>
    /// Removes the entries of every part that is not among these: its project is gone.
    /// </summary>
    public void RemoveExcept(IEnumerable<string> partKeys)
    {
        var wanted = new HashSet<string>(StringComparer.Ordinal);

        foreach(var partKey in partKeys)
        {
            wanted.Add(HashedName.Of(partKey));
        }

        foreach(var path in FindEntryFiles())
        {
            var fileName = Path.GetFileName(path).AsSpan();
            var dot = fileName.IndexOf('.');
            var stem = dot < 0 ? fileName : fileName.Slice(0, dot);

            if(!wanted.Contains(stem.ToString()))
                _fileSystem.DeleteFile(path);
        }
    }

    private List<string> FindEntryFiles()
    {
        try
        {
            var none = new List<string>();
            var files = new List<string>();

            files.AddRange(_fileSystem.FindFiles(_folder, LogExtension, none));
            files.AddRange(_fileSystem.FindFiles(_folder, KeyExtension, none));
            return files;
        }
        catch(DirectoryNotFoundException)
        {
            return new List<string>();
        }
    }
}