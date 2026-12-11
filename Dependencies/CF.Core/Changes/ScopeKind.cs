namespace CF.Core.Changes;

/// <summary>
/// What a review is asked to look at.
/// </summary>
public enum ScopeKind
{
    /// <summary>
    /// The refs of a push, as git's pre-push hook names them.
    /// </summary>
    Push,

    /// <summary>
    /// What is staged in the index.
    /// </summary>
    Staged,

    /// <summary>
    /// What lies between two named revisions.
    /// </summary>
    Range,

    /// <summary>
    /// The whole of a folder, as the last commit holds it.
    /// </summary>
    WholeFolder,

    /// <summary>
    /// What the working folder changed and is not staged: each changed file judged as it lies on disk, against the active
    /// index. No commit or tree of git holds what is reviewed.
    /// </summary>
    Unstaged
}