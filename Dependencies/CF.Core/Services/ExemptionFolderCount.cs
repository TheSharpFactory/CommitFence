namespace CF.Core.Services;

/// <summary>The number of exemptions a folder contains and its depth in the repository.</summary>
internal sealed class ExemptionFolderCount
{
    public ExemptionFolderCount(string path, int count, int depth)
    {
        Path = path;
        Count = count;
        Depth = depth;
    }

    public string Path { get; }

    public int Count { get; }

    public int Depth { get; }
}