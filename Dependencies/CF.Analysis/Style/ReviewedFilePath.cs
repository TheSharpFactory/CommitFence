namespace CF.Analysis.Style;

/// <summary>
/// The path, relative to the repository, of the one file a resolved rule was made for.
/// </summary>
internal sealed class ReviewedFilePath
{
    private readonly string _path;

    public ReviewedFilePath(string path)
    {
        _path = path;
    }

    /// <summary>
    /// Whether a path names the file, compared as the file system of this machine compares paths: what the disk spells and
    /// what git spells may differ in letter case on Windows.
    /// </summary>
    /// <param name="path">A path relative to the repository, with forward slashes.</param>
    /// <returns>True for the file's own path.</returns>
    public bool IsSameAs(string path)
    {
        return string.Equals(_path, path, FilePaths.Comparison());
    }
}