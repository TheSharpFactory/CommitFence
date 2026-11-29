using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Decides what a push must compile: the units that own changed files and every unit that depends on them, directly or
/// not, plus what those need built first.
/// </summary>
/// <remarks>
/// Only the units that own changed files are always compiled again; the others may be answered from what their last
/// compile kept, when it still holds.
/// </remarks>
internal static class ChangeSelector
{
    private static readonly IReadOnlyList<string> _buildWideFiles = new List<string> { "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props", "global.json", "nuget.config" };

    /// <summary>
    /// Whether a change to the file makes the build necessary.
    /// </summary>
    /// <remarks>
    /// The files that do are a source file, a project file, a file that decides how everything below it is built, a
    /// file that a project may import, or any other file inside the folder of a project.
    /// </remarks>
    public static bool IsConcern(string fullPath, IReadOnlyList<string> projectFolders)
    {
        if(IsSourceFile(fullPath) || IsProjectFile(fullPath) || IsBuildInput(fullPath))
            return true;

        foreach(var folder in projectFolders)
        {
            if(ToolchainPaths.IsUnder(folder, fullPath))
                return true;
        }

        return false;
    }

    public static bool IsSourceFile(string path)
    {
        return path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsProjectFile(string path)
    {
        return path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A file that decides how everything below its folder is built.
    /// </summary>
    public static bool IsBuildWideFile(string path)
    {
        var fileName = Path.GetFileName(path);

        foreach(var candidate in _buildWideFiles)
        {
            if(string.Equals(fileName, candidate, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return fileName.StartsWith("Directory.Build.", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A .props or .targets file of any name: a project can import it from anywhere, and nothing but the build says
    /// which project does.
    /// </summary>
    public static bool IsImportableFile(string path)
    {
        return path.EndsWith(".props", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".targets", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsBuildInput(string path)
    {
        return IsBuildWideFile(path) || IsImportableFile(path);
    }

    // These changes seed every unit, even when nothing in its project file refers to the changed path.
    public static bool RequiresAllProjects(IReadOnlyList<ChangedFile> files)
    {
        foreach(var file in files)
        {
            if(IsImportableFile(file.Path))
                return true;

            if(IsProjectFile(file.Path) && (file.Status == ChangeStatus.Deleted || file.Status == ChangeStatus.Renamed))
                return true;

            if(file.PreviousPath != null && (IsImportableFile(file.PreviousPath) || IsProjectFile(file.PreviousPath)))
                return true;
        }

        return false;
    }

    // A removed source outside all readable projects may have been linked from anywhere.
    public static bool RequiresDeletedSourceFallback(IReadOnlyList<ProjectEvaluation> evaluations, string treeFolder, IReadOnlyList<ChangedFile> files)
    {
        var projectFolders = new List<string>();

        foreach(var evaluation in evaluations)
        {
            if(evaluation.Units.Count > 0)
                projectFolders.Add(ToolchainPaths.FolderOf(evaluation.Project.Path));
        }

        foreach(var file in files)
        {
            if(file.Status == ChangeStatus.Deleted && IsOutsideSource(file.Path, treeFolder, projectFolders))
                return true;

            if(file.PreviousPath != null && IsOutsideSource(file.PreviousPath, treeFolder, projectFolders))
                return true;
        }

        return false;
    }

    private static bool IsOutsideSource(string path, string treeFolder, IReadOnlyList<string> projectFolders)
    {
        if(!IsSourceFile(path))
            return false;

        var fullPath = ToolchainPaths.Combine(treeFolder, path);

        foreach(var folder in projectFolders)
        {
            if(ToolchainPaths.IsUnder(folder, fullPath))
                return false;
        }

        return true;
    }

    /// <summary>
    /// The plan for a change: the units that own the changed files and every unit that depends on them, plus what those
    /// need built first.
    /// </summary>
    public static BuildPlan SelectForChange(UnitGraph graph, string treeFolder, IReadOnlyList<ChangedFile> changedFiles)
    {
        var notCovered = new List<string>();
        var seeds = new SeedCollector(graph, treeFolder, notCovered).Collect(changedFiles);

        return CreatePlan(graph, Close(seeds, graph.DependentsOf), KeysOf(seeds), notCovered);
    }

    /// <summary>
    /// The plan for the whole of a folder: the units that own its files, plus what those need built first. What depends
    /// on them lies outside the target and is not judged, so it is not built; and a file that any project may import
    /// selects nothing, because the projects under the target are selected by their own files.
    /// </summary>
    public static BuildPlan SelectForWholeReview(UnitGraph graph, string treeFolder, IReadOnlyList<ChangedFile> files)
    {
        var notCovered = new List<string>();
        var nonImportable = new List<ChangedFile>(files.Count);

        foreach(var file in files)
        {
            if(!IsImportableFile(file.Path))
                nonImportable.Add(file);
        }

        var seeds = new SeedCollector(graph, treeFolder, notCovered).Collect(nonImportable);

        return CreatePlan(graph, seeds, new HashSet<string>(StringComparer.Ordinal), notCovered);
    }

    /// <summary>
    /// The plan to answer for these parts, found by their keys in this tree: the units that have them, and what those
    /// need built first.
    /// </summary>
    /// <remarks>
    /// A part that this tree does not have is left out: the project is new, or gone.
    /// </remarks>
    public static BuildPlan SelectParts(UnitGraph graph, string treeFolder, IReadOnlyList<string> parts)
    {
        var wanted = new HashSet<string>(ToolchainPaths.Comparer);

        foreach(var part in parts)
        {
            wanted.Add(part);
        }

        var seeds = new List<ProjectUnit>();

        foreach(var unit in graph.Units)
        {
            if(wanted.Contains(unit.PartKeyIn(treeFolder)))
                seeds.Add(unit);
        }

        var needed = Close(seeds, graph.PrerequisitesOf);

        return new BuildPlan(KeysOf(seeds), new HashSet<string>(StringComparer.Ordinal), BuildOrderBuilder.Order(needed, graph), new List<string>());
    }

    private static BuildPlan CreatePlan(UnitGraph graph, IReadOnlyList<ProjectUnit> reviewed, IReadOnlySet<string> ownerKeys, List<string> notCovered)
    {
        var needed = Close(reviewed, graph.PrerequisitesOf);

        return new BuildPlan(KeysOf(reviewed), ownerKeys, BuildOrderBuilder.Order(needed, graph), notCovered);
    }

    private static HashSet<string> KeysOf(IReadOnlyList<ProjectUnit> units)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach(var unit in units)
        {
            keys.Add(unit.Key);
        }

        return keys;
    }

    private static List<ProjectUnit> Close(IReadOnlyList<ProjectUnit> start, Func<ProjectUnit, IReadOnlyList<ProjectUnit>> next)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var found = new List<ProjectUnit>();
        var pending = new Stack<ProjectUnit>();

        foreach(var unit in start)
        {
            if(seen.Add(unit.Key))
            {
                found.Add(unit);
                pending.Push(unit);
            }
        }

        while(pending.Count > 0)
        {
            foreach(var unit in next(pending.Pop()))
            {
                if(seen.Add(unit.Key))
                {
                    found.Add(unit);
                    pending.Push(unit);
                }
            }
        }

        return found;
    }
}