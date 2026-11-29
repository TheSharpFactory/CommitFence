using System.Collections.Generic;
using CF.Core.Changes;

namespace CF.Core.Code;

/// <summary>
/// The language's own tools, run on the private copy of the tree under review: for C# the team's compiler through the
/// build.
/// </summary>
/// <remarks>
/// It turns what those tools report into findings and says what it covered. It never
/// changes the reviewed repository and never installs anything.
/// </remarks>
public interface IToolchain
{
    /// <summary>
    /// The changed files that make the toolchain necessary, judged on the tree they were changed in: a source file, a
    /// file that decides how the sources are built, and any other file that lies inside a project, since the build
    /// compiles or packs it.
    /// </summary>
    /// <param name="treeFolder">The root folder of the tree in which the files changed.</param>
    /// <param name="files">The candidate changed files to filter.</param>
    /// <returns>The subset of <paramref name="files"/> that require running the toolchain.</returns>
    IReadOnlyList<ChangedFile> FilesOfConcern(string treeFolder, IReadOnlyList<ChangedFile> files);

    /// <summary>
    /// Whether the path names a project file of this toolchain: the file that says what one project is built from.
    /// </summary>
    /// <param name="path">The repository-relative file path to inspect.</param>
    /// <returns><c>true</c> if <paramref name="path"/> is a project definition file for this toolchain; otherwise, <c>false</c>.</returns>
    bool IsProjectFile(string path);

    /// <summary>
    /// Runs the tools on the tree and reports.
    /// </summary>
    /// <remarks>
    /// A machine that is not ready, a project that cannot be built and a part that could not be checked are coverage
    /// entries that are not reviewed, never an exception and never a pass.
    /// </remarks>
    /// <param name="request">The checkout folder, changed files, settings, and log folder for the run.</param>
    /// <returns>The toolchain findings and per-target coverage outcomes.</returns>
    ToolchainResult Run(ToolchainRequest request);

    /// <summary>
    /// Drops what the toolchain kept for the private copy that was at this tree folder, because the copy was removed.
    /// </summary>
    /// <remarks>
    /// It never fails: what cannot be dropped now is left.
    /// </remarks>
    /// <param name="treeFolder">The full path the removed copy's tree folder had.</param>
    void Forget(string treeFolder);
}