namespace CF.Core.Code;

/// <summary>
/// The language's own tools: what a review still asks of them is which files are project files.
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
}