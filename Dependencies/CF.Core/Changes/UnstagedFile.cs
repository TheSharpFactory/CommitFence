namespace CF.Core.Changes;

/// <summary>A file with changes that are not staged.</summary>
public sealed record UnstagedFile
{
    /// <summary>
    /// Creates the file.
    /// </summary>
    /// <param name="path">The path from the top of the repository.</param>
    /// <param name="isNew">Whether the last commit does not have the file: it is new, not changed.</param>
    public UnstagedFile(string path, bool isNew)
    {
        Path = path;
        IsNew = isNew;
    }

    /// <summary>The path from the top of the repository.</summary>
    public string Path { get; }

    /// <summary>Whether the last commit does not have the file: it is new, not changed.</summary>
    public bool IsNew { get; }
}