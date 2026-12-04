using System;
using System.IO;

namespace CF.Analysis.Build;

/// <summary>
/// Tells what a file is to the build of a C# project from its name. MSBuild finds Directory.Build.props and
/// Directory.Build.targets by their exact name through the file system, so those names are compared as the file system
/// compares names: without regard to case on Windows, with it on Linux and macOS. The ending of a project file is compared
/// without regard to case.
/// </summary>
internal static class BuildFileNames
{
    private static string PropsName { get; } = "Directory.Build.props";

    private static string TargetsName { get; } = "Directory.Build.targets";

    private static string ProjectEnding { get; } = ".csproj";

    /// <summary>
    /// What the file is to the build.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The role; none for a file the reading of usings does not take.</returns>
    public static BuildFileRole RoleOf(string path)
    {
        var name = Path.GetFileName(path);

        if(string.Equals(name, PropsName, FilePaths.Comparison()))
            return BuildFileRole.Props;

        if(string.Equals(name, TargetsName, FilePaths.Comparison()))
            return BuildFileRole.Targets;

        if(name.EndsWith(ProjectEnding, StringComparison.OrdinalIgnoreCase))
            return BuildFileRole.Project;

        return BuildFileRole.None;
    }

    /// <summary>
    /// Whether the build of every project at or below the file's folder reads the file, the nearest one of its name.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>True for Directory.Build.props and Directory.Build.targets.</returns>
    public static bool IsShared(string path)
    {
        var role = RoleOf(path);

        return role == BuildFileRole.Props || role == BuildFileRole.Targets;
    }
}