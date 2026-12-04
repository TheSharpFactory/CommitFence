namespace CF.Analysis.Build;

/// <summary>
/// Where a property became one that cannot be told without building: the file, and what in it cannot be told.
/// </summary>
internal sealed class BuildOrigin
{
    public BuildOrigin(string file, string what)
    {
        File = file;
        What = what;
    }

    /// <summary>The full path of the file.</summary>
    public string File { get; }

    /// <summary>What cannot be told, as the start of a sentence: the condition of an element, the value of an element.</summary>
    public string What { get; }
}