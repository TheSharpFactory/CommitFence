using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis.Build;
using CF.Core.Rules;

namespace CF.Analysis;

/// <summary>
/// Finds the C# files under a folder.
/// </summary>
internal sealed class SourceFolder
{
    private static string SourceEnding { get; } = ".cs";

    private static string ProjectEnding { get; } = ".csproj";

    private readonly List<string> _code = new List<string>();
    private readonly List<string> _projects = new List<string>();
    private readonly List<string> _shared = new List<string>();
    private readonly FolderExclusions _exclusions;

    private SourceFolder(FolderExclusions exclusions)
    {
        _exclusions = exclusions;
    }

    /// <summary>
    /// Every C# file under the folder, except under a folder below it named .git, bin or obj, which hold what git and a build
    /// write, under a folder that is a symbolic link or a junction, and a file that is a symbolic link.
    /// </summary>
    /// <param name="folder">An existing folder.</param>
    /// <returns>The full path of each file, in ordinal order.</returns>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    public static IReadOnlyList<string> FilesUnder(string folder)
    {
        return Walk(folder, null).Code;
    }

    /// <summary>
    /// Every C# file, every project file and every Directory.Build.props and Directory.Build.targets under the folder, except
    /// under a folder below it named .git, bin or obj, under a folder that is a symbolic link or a junction and under a folder
    /// the exclusions leave out, and except a file that is a symbolic link, in one walk of the folder: nothing above the folder
    /// is looked at, and the folder given is read whether it is a link or not. A folder left out is neither opened nor listed.
    /// The exclusions know the repository's top folder, so they also tell whether the folder given is left out, itself or
    /// because a folder between it and the top is: then nothing is met. Without them its place in a repository is not known,
    /// and it is read whatever its own name and the names above it are.
    /// </summary>
    /// <param name="folder">An existing folder.</param>
    /// <param name="exclusions">The folders to leave out beside those named .git, bin and obj; null for no others.</param>
    /// <returns>The full paths of the C# files, of the project files and of the shared build files, each in ordinal order.</returns>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    public static SourceFiles Walk(string folder, FolderExclusions exclusions)
    {
        var root = Path.GetFullPath(folder);

        if(!Directory.Exists(root))
            throw new DirectoryNotFoundException("The folder does not exist: " + folder);

        var walk = new SourceFolder(exclusions);

        if(!walk.IsExcluded(root))
            walk.Collect(root);

        walk._code.Sort(StringComparer.Ordinal);
        walk._projects.Sort(StringComparer.Ordinal);
        walk._shared.Sort(StringComparer.Ordinal);

        return new SourceFiles(walk._code, walk._projects, walk._shared);
    }

    private void Collect(string folder)
    {
        var directory = new DirectoryInfo(folder);

        foreach(var file in directory.EnumerateFiles())
        {
            if(IsLink(file))
                continue;

            if(file.Name.EndsWith(SourceEnding, FilePaths.Comparison()))
            {
                _code.Add(file.FullName);
            }
            else if(file.Name.EndsWith(ProjectEnding, StringComparison.OrdinalIgnoreCase))
            {
                _projects.Add(file.FullName);
            }
            else if(BuildFileNames.IsShared(file.Name))
            {
                _shared.Add(file.FullName);
            }
        }

        foreach(var child in directory.EnumerateDirectories())
        {
            if(FolderExclusions.IsBuiltInFolder(child.Name.AsSpan()) || IsExcluded(child.FullName) || IsLink(child))
                continue;

            Collect(child.FullName);
        }
    }

    // only the path is compared: the folder is not opened to tell
    private bool IsExcluded(string folder)
    {
        if(_exclusions == null)
            return false;

        return _exclusions.ExcludesFolder(folder);
    }

    // A symbolic link or a junction leads wherever its target is, also outside the folder walked. The reparse point attribute
    // alone does not tell: folders kept by OneDrive and similar programs carry it and are ordinary folders, so it only avoids
    // asking for the link target of an entry that cannot be a link. An entry whose test fails is treated as a link: what
    // cannot be told is not followed.
    private static bool IsLink(FileSystemInfo entry)
    {
        try
        {
            if(!entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return false;

            return entry.LinkTarget != null;
        }
        catch(IOException)
        {
            return true;
        }
        catch(UnauthorizedAccessException)
        {
            return true;
        }
    }
}