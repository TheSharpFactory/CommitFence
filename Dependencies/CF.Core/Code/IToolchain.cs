namespace CF.Core.Code;

/// <summary>
/// The language's own tools: what a review still asks of them is which files are project files, and to drop what an
/// older version kept on disk.
/// </summary>
/// <remarks>
/// It never changes the reviewed repository and never installs anything.
/// </remarks>
public interface IToolchain
{
    /// <summary>
    /// Whether the path names a project file of this toolchain: the file that says what one project is built from.
    /// </summary>
    /// <param name="path">The repository-relative file path to inspect.</param>
    /// <returns><c>true</c> if <paramref name="path"/> is a project definition file for this toolchain; otherwise, <c>false</c>.</returns>
    bool IsProjectFile(string path);

    /// <summary>
    /// Drops what the toolchain kept for the private copy that was at this tree folder, because the copy was removed.
    /// </summary>
    /// <remarks>
    /// It never fails: what cannot be dropped now is left.
    /// </remarks>
    /// <param name="treeFolder">The full path the removed copy's tree folder had.</param>
    void Forget(string treeFolder);
}