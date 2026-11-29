using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Finds every C# project file of the tree. Folders that hold build outputs or other people's code are not entered.
/// </summary>
internal sealed class ProjectFinder
{
    private static readonly IReadOnlyList<string> _skippedFolders = new List<string> { "bin", "obj", "node_modules", ".git" };

    private readonly IFileSystem _fileSystem;

    public ProjectFinder(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public IReadOnlyList<ProjectFile> Find(string treeFolder)
    {
        var rawPaths = _fileSystem.FindFiles(treeFolder, ".csproj", _skippedFolders);
        var paths = new List<string>(rawPaths.Count);
        var nameCounts = new Dictionary<string, int>(ToolchainPaths.Comparer);

        foreach(var rawPath in rawPaths)
        {
            var normalized = ToolchainPaths.Normalize(rawPath);
            var name = Path.GetFileNameWithoutExtension(normalized);

            paths.Add(normalized);
            nameCounts.TryGetValue(name, out var count);
            nameCounts[name] = count + 1;
        }

        var projects = new List<ProjectFile>(paths.Count);

        foreach(var path in paths)
        {
            projects.Add(new ProjectFile(path, DisplayNameOf(treeFolder, path, nameCounts)));
        }

        return projects;
    }

    private static string DisplayNameOf(string treeFolder, string path, Dictionary<string, int> nameCounts)
    {
        var name = Path.GetFileNameWithoutExtension(path);

        return nameCounts[name] == 1 ? name : ToolchainPaths.RelativeTo(treeFolder, path);
    }
}