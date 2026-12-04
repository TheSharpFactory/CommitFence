using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis.Build;

namespace CF.Analysis;

/// <summary>
/// Finds the C# files under a folder.
/// </summary>
internal static class SourceFolder
{
    private static string SourceEnding { get; } = ".cs";

    private static string ProjectEnding { get; } = ".csproj";

    private static string BinFolder { get; } = "bin";

    private static string ObjFolder { get; } = "obj";

    /// <summary>
    /// Every C# file under the folder, except under a folder named bin or obj, which hold what a build writes, under a
    /// folder that is a symbolic link or a junction, and a file that is a symbolic link.
    /// </summary>
    /// <param name="folder">An existing folder.</param>
    /// <returns>The full path of each file, in ordinal order.</returns>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    public static IReadOnlyList<string> FilesUnder(string folder)
    {
        return Walk(folder).Code;
    }

    /// <summary>
    /// Every C# file, every project file and every Directory.Build.props and Directory.Build.targets under the folder, except
    /// under a folder named bin or obj and under a folder that is a symbolic link or a junction, and except a file that is a
    /// symbolic link, in one walk of the folder: nothing above the folder is looked at, and the folder given is read whether
    /// it is a link or not.
    /// </summary>
    /// <param name="folder">An existing folder.</param>
    /// <returns>The full paths of the C# files, of the project files and of the shared build files, each in ordinal order.</returns>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    public static SourceFiles Walk(string folder)
    {
        var root = Path.GetFullPath(folder);

        if(!Directory.Exists(root))
            throw new DirectoryNotFoundException("The folder does not exist: " + folder);

        var code = new List<string>();
        var projects = new List<string>();
        var shared = new List<string>();

        Collect(root, code, projects, shared);
        code.Sort(StringComparer.Ordinal);
        projects.Sort(StringComparer.Ordinal);
        shared.Sort(StringComparer.Ordinal);

        return new SourceFiles(code, projects, shared);
    }

    private static void Collect(string folder, List<string> code, List<string> projects, List<string> shared)
    {
        var directory = new DirectoryInfo(folder);

        foreach(var file in directory.EnumerateFiles())
        {
            if(IsLink(file))
                continue;

            if(file.Name.EndsWith(SourceEnding, FilePaths.Comparison()))
            {
                code.Add(file.FullName);
            }
            else if(file.Name.EndsWith(ProjectEnding, StringComparison.OrdinalIgnoreCase))
            {
                projects.Add(file.FullName);
            }
            else if(BuildFileNames.IsShared(file.Name))
            {
                shared.Add(file.FullName);
            }
        }

        foreach(var child in directory.EnumerateDirectories())
        {
            if(!IsBuildOutput(child.Name) && !IsLink(child))
                Collect(child.FullName, code, projects, shared);
        }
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

    private static bool IsBuildOutput(string name)
    {
        var comparer = FilePaths.Comparer();

        return comparer.Equals(name, BinFolder) || comparer.Equals(name, ObjFolder);
    }
}