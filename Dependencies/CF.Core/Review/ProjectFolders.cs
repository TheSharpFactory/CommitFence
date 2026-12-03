using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// Finds the folder of the project a file belongs to: the nearest folder, from the file's own folder up to the repository's
/// folder, that holds a project file of the language. One instance serves one review, so each folder is listed at most once.
/// </summary>
/// <remarks>
/// It looks at the folders between a file and the repository's folder, the repository's included, and at nothing above the
/// repository's folder.
/// </remarks>
internal sealed class ProjectFolders
{
    private readonly IFileSystem _fileSystem;
    private readonly IToolchain _toolchain;
    private readonly Dictionary<string, bool> _holdsProjectFile;

    public ProjectFolders(IFileSystem fileSystem, IToolchain toolchain)
    {
        _fileSystem = fileSystem;
        _toolchain = toolchain;
        _holdsProjectFile = new Dictionary<string, bool>(StringComparer.FromComparison(Comparison()));
    }

    /// <summary>
    /// The folder of the file's project.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder, which the search never goes above.</param>
    /// <param name="file">The full path of the file.</param>
    /// <returns>The full path of the nearest folder with a project file; null when there is none, and when the file is not under the repository's folder.</returns>
    public string Find(string repositoryFolder, string file)
    {
        if(_toolchain == null)
            return null;

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repositoryFolder));
        var folder = Path.GetDirectoryName(Path.GetFullPath(file));

        return Search(root, folder);
    }

    /// <summary>
    /// The folder of the project a folder belongs to.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder, which the search never goes above.</param>
    /// <param name="folder">The full path of the folder, which is looked at first.</param>
    /// <returns>The full path of the nearest folder with a project file, the folder itself and the repository's folder included; null when there is none, and when the folder is not at or under the repository's folder.</returns>
    public string FindForFolder(string repositoryFolder, string folder)
    {
        if(_toolchain == null)
            return null;

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repositoryFolder));
        var start = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

        return Search(root, start);
    }

    private string Search(string root, string folder)
    {
        if(folder == null || !IsAtOrUnder(folder, root))
            return null;

        while(folder != null)
        {
            if(HoldsProjectFile(folder))
                return folder;

            if(string.Equals(folder, root, Comparison()))
                return null;

            folder = Path.GetDirectoryName(folder);
        }

        return null;
    }

    private static bool IsAtOrUnder(string folder, string root)
    {
        if(string.Equals(folder, root, Comparison()))
            return true;

        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;

        return folder.StartsWith(prefix, Comparison());
    }

    private bool HoldsProjectFile(string folder)
    {
        if(_holdsProjectFile.TryGetValue(folder, out var known))
            return known;

        var holds = ListsAProjectFile(folder);

        _holdsProjectFile.Add(folder, holds);

        return holds;
    }

    private bool ListsAProjectFile(string folder)
    {
        try
        {
            foreach(var path in _fileSystem.ListFiles(folder))
            {
                if(_toolchain.IsProjectFile(path))
                    return true;
            }
        }
        catch(IOException)
        {
            // a folder that cannot be listed holds no project file
        }
        catch(UnauthorizedAccessException)
        {
            // a folder that cannot be listed holds no project file
        }

        return false;
    }

    // paths are compared without regard to case where the file system does not tell them apart (Windows)
    private static StringComparison Comparison()
    {
        if(OperatingSystem.IsWindows())
            return StringComparison.OrdinalIgnoreCase;

        return StringComparison.Ordinal;
    }
}