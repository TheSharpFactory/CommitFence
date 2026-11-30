namespace CF.Analysis;

/// <summary>
/// Which file the walker reads and what it is told about it.
/// </summary>
internal sealed class FileWalk
{
    /// <summary>The full path of the file, which the artifacts and the findings carry; null for a fragment of code.</summary>
    public string Path { get; init; }

    /// <summary>The path relative to the folder analysed, with forward slashes, that the file's name and folder are read from; null for a fragment.</summary>
    public string NamedPath { get; init; }

    /// <summary>Whether the const fields of the other files are joined afterwards.</summary>
    public bool JoinsConstFields { get; init; }
}