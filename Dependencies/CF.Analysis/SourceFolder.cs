using System;
using System.Collections.Generic;
using System.IO;

namespace CF.Analysis;

/// <summary>
/// Finds the C# files under a folder.
/// </summary>
internal static class SourceFolder
{
    private static string SourcePattern { get; } = "*.cs";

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
        var root = Path.GetFullPath(folder);

        if(!Directory.Exists(root))
            throw new DirectoryNotFoundException("The folder does not exist: " + folder);

        var files = new List<string>();

        Collect(root, files);
        files.Sort(StringComparer.Ordinal);

        return files;
    }

    private static void Collect(string folder, List<string> files)
    {
        files.AddRange(Directory.GetFiles(folder, SourcePattern));

        foreach(var child in Directory.GetDirectories(folder))
        {
            if(!IsBuildOutput(Path.GetFileName(child)))
                Collect(child, files);
        }
    }

    private static bool IsBuildOutput(string name)
    {
        var comparer = FilePaths.Comparer();

        return comparer.Equals(name, BinFolder) || comparer.Equals(name, ObjFolder);
    }
}