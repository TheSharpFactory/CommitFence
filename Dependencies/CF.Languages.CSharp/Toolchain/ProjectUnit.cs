using System.Collections.Generic;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// One project built for one target framework: the unit the review compiles, and the unit a log and a coverage entry
/// belong to.
/// </summary>
internal sealed class ProjectUnit
{
    public ProjectFile Project { get; init; }

    public string Framework { get; init; }

    /// <summary>
    /// The full paths of the source files the build says this project compiles for this framework.
    /// </summary>
    public IReadOnlySet<string> CompileFiles { get; init; }

    /// <summary>
    /// The full paths of the project files this project references, for this framework.
    /// </summary>
    public IReadOnlyList<string> ReferencedProjects { get; init; }

    /// <summary>
    /// The compiler's output assembly in obj: removing it makes the next build compile again.
    /// </summary>
    public string IntermediateAssembly { get; init; }

    /// <summary>
    /// The conditional compilation symbols the build defines for this project and framework: the project's own, the
    /// ones the SDK adds for the framework, and DEBUG or TRACE as its configuration says.
    /// </summary>
    public IReadOnlyList<string> DefineConstants { get; init; }

    /// <summary>
    /// What the repository itself sets CustomAfterDirectoryBuildTargets to, or an empty text: the build of the review
    /// passes it on, so that the slot we use is not taken from the repository.
    /// </summary>
    public string RepositoryAfterTargets { get; init; }

    /// <summary>
    /// The full paths of the two files a restore writes for this project, through which its packages set properties and
    /// items of the build (one imported before the project's own lines, one after), or none when the build names no
    /// folder for them: the evaluation read the project as these files were at that moment.
    /// </summary>
    public IReadOnlyList<string> PackageImportFiles { get; init; }

    public string Key
    {
        get { return Project.Path + "|" + Framework; }
    }

    public string Label
    {
        get { return $"{Project.DisplayName} ({Framework})"; }
    }

    /// <summary>
    /// The project file relative to the tree, a bar and the framework: the same in every tree that holds the project.
    /// </summary>
    public string PartKeyIn(string treeFolder)
    {
        return ToolchainPaths.RelativeTo(treeFolder, Project.Path) + "|" + Framework;
    }
}