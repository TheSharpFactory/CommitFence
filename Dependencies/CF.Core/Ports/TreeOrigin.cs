namespace CF.Core.Ports;

/// <summary>
/// Where a tree under review comes from, which decides the index git reads when it compares the tree with the working
/// folder.
/// </summary>
public enum TreeOrigin
{
    /// <summary>
    /// The tree was written from what is staged: the index the caller of the program works with is the one to read.
    /// </summary>
    StagedIndex,

    /// <summary>
    /// The tree is the one of a commit: the repository's own index is read, whatever index the caller names.
    /// </summary>
    Commit
}