using System;
using System.Collections.Generic;
using System.IO;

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
    /// Every C# file under the folder, except under a folder named bin or obj, which hold what a build writes.
    /// </summary>
    /// <param name="folder">An existing folder.</param>
    /// <returns>The full path of each file, in ordinal order.</returns>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    public static IReadOnlyList<string> FilesUnder(string folder)
    {
        return Walk(folder).Code;
    }

    /// <summary>
    /// Every C# file and every project file under the folder, except under a folder named bin or obj, in one walk of the
    /// folder: nothing above the folder is looked at.
    /// </summary>
    /// <param name="folder">An existing folder.</param>
    /// <returns>The full paths of the C# files and of the project files, each in ordinal order.</returns>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    public static SourceFiles Walk(string folder)
    {
        var root = Path.GetFullPath(folder);

        if(!Directory.Exists(root))
            throw new DirectoryNotFoundException("The folder does not exist: " + folder);

        var code = new List<string>();
        var projects = new List<string>();

        Collect(root, code, projects);
        code.Sort(StringComparer.Ordinal);
        projects.Sort(StringComparer.Ordinal);

        return new SourceFiles(code, projects);
    }

    private static void Collect(string folder, List<string> code, List<string> projects)
    {
        foreach(var file in Directory.GetFiles(folder))
        {
            if(file.EndsWith(SourceEnding, FilePaths.Comparison()))
            {
                code.Add(file);
            }
            else if(file.EndsWith(ProjectEnding, StringComparison.OrdinalIgnoreCase))
            {
                projects.Add(file);
            }
        }

        foreach(var child in Directory.GetDirectories(folder))
        {
            if(!IsBuildOutput(Path.GetFileName(child)))
                Collect(child, code, projects);
        }
    }

    private static bool IsBuildOutput(string name)
    {
        var comparer = FilePaths.Comparer();

        return comparer.Equals(name, BinFolder) || comparer.Equals(name, ObjFolder);
    }
}