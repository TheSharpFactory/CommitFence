using System.Collections.Generic;

namespace CF.Core.Review;

/// <summary>
/// Where a review finds and reads the files that say how a project is built: the working folder, or the tree git holds for
/// the change under review. Paths are full paths in the working folder in both.
/// </summary>
internal interface IProjectFileStore
{
    /// <summary>
    /// Tells the stores of one review apart: empty for the working folder, the tree for git's.
    /// </summary>
    string Key { get; }

    /// <summary>
    /// The files directly in a folder.
    /// </summary>
    /// <param name="folder">The full path of the folder.</param>
    /// <returns>The full path of each file; empty when the folder holds none or cannot be listed.</returns>
    IReadOnlyList<string> FilesIn(string folder);

    /// <summary>
    /// The text of a file.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <returns>The text; null when there is no such file or it cannot be read.</returns>
    string ReadText(string path);
}