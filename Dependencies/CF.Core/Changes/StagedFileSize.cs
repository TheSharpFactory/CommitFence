namespace CF.Core.Changes;

/// <summary>How many lines a staged file has.</summary>
public sealed record StagedFileSize
{
    /// <summary>
    /// Creates the size.
    /// </summary>
    /// <param name="path">The path from the top of the repository.</param>
    /// <param name="lines">The number of lines of the staged copy.</param>
    public StagedFileSize(string path, int lines)
    {
        Path = path;
        Lines = lines;
    }

    /// <summary>The path from the top of the repository.</summary>
    public string Path { get; }

    /// <summary>The number of lines of the staged copy.</summary>
    public int Lines { get; }
}