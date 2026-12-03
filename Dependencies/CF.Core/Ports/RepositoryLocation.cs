using System;
using System.IO;

namespace CF.Core.Ports;

/// <summary>
/// Where a git repository is on the machine: the folder the developer works in and git's own folder, and, when git was
/// asked from a folder, that folder and its place in the repository.
/// </summary>
public sealed class RepositoryLocation
{
    /// <summary>
    /// Creates a location.
    /// </summary>
    /// <param name="workFolder">The top folder of the developer's working tree.</param>
    /// <param name="gitDirectory">The absolute path to git's objects, refs, and index directory.</param>
    public RepositoryLocation(string workFolder, string gitDirectory)
    {
        WorkFolder = workFolder;
        GitDirectory = gitDirectory;
    }

    /// <summary>
    /// Creates a location found from a folder.
    /// </summary>
    /// <param name="workFolder">The top folder of the developer's working tree.</param>
    /// <param name="gitDirectory">The absolute path to git's objects, refs, and index directory.</param>
    /// <param name="startFolder">The folder git was asked from, as it was given.</param>
    /// <param name="startPrefix">Git's path of that folder in the repository, ending with <c>/</c>; empty at the top folder.</param>
    public RepositoryLocation(string workFolder, string gitDirectory, string startFolder, string startPrefix)
    {
        WorkFolder = workFolder;
        GitDirectory = gitDirectory;
        StartFolder = startFolder;
        StartPrefix = startPrefix;
    }

    /// <summary>
    /// The top folder of the developer's working tree.
    /// </summary>
    public string WorkFolder { get; }

    /// <summary>
    /// The folder that holds git's objects, refs and index, as an absolute path.
    /// </summary>
    public string GitDirectory { get; }

    /// <summary>
    /// The folder git was asked from, as it was given; null when the location was not found from a folder.
    /// </summary>
    public string StartFolder { get; }

    /// <summary>
    /// Git's path of <see cref="StartFolder"/> in the repository, ending with <c>/</c>; empty at the top folder, null when
    /// the location was not found from a folder.
    /// </summary>
    public string StartPrefix { get; }

    /// <summary>
    /// The path git knows a file or folder by. A path at or below the folder git was asked from is named from that
    /// folder's place in the repository, so a folder reached through a link gives the same path as the real one; any
    /// other path is named relative to the top folder of the working tree. Nothing is read from the disk.
    /// </summary>
    /// <param name="fullPath">The full path of the file or folder.</param>
    /// <returns>The path relative to the top folder, with <c>/</c> between its parts and none at the end; empty for the top folder itself; starting with <c>..</c> when it lies outside.</returns>
    public string PathOf(string fullPath)
    {
        var path = Path.GetFullPath(fullPath);

        if(StartFolder != null && StartPrefix != null)
        {
            var start = Path.TrimEndingDirectorySeparator(Path.GetFullPath(StartFolder));

            if(IsAtOrUnder(path, start))
                return Normalised(StartPrefix + RelativeTo(start, path));
        }

        return Normalised(RelativeTo(WorkFolder, path));
    }

    private static string RelativeTo(string folder, string path)
    {
        var relative = Path.GetRelativePath(folder, path);

        if(string.Equals(relative, ".", StringComparison.Ordinal))
            return string.Empty;

        return relative;
    }

    private static string Normalised(string path)
    {
        return path.Replace(Path.DirectorySeparatorChar, '/').TrimEnd('/');
    }

    private static bool IsAtOrUnder(string path, string folder)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(path);

        if(string.Equals(trimmed, folder, PathComparison()))
            return true;

        var prefix = Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;

        return trimmed.StartsWith(prefix, PathComparison());
    }

    // Paths are compared without regard to case where the file system does not tell them apart (Windows), as the reviews do.
    private static StringComparison PathComparison()
    {
        if(OperatingSystem.IsWindows())
            return StringComparison.OrdinalIgnoreCase;

        return StringComparison.Ordinal;
    }
}