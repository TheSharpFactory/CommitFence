namespace CF.Core.Review;

/// <summary>
/// Names one file of one tree a review read: the key of the sources a result keeps, so that two keys
/// with the same tree and path are equal.
/// </summary>
internal readonly record struct SourceKey
{
    public SourceKey(string tree, string path)
    {
        Tree = tree;
        Path = path;
    }

    public string Tree { get; }

    public string Path { get; }
}