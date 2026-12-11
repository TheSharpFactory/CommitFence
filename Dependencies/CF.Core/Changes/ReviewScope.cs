using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// What a review is asked to look at: the refs of a push, what is staged, a range of two revisions, the whole of a
/// folder, or what the working folder changed and is not staged.
/// </summary>
public sealed class ReviewScope
{
    private ReviewScope(ScopeKind kind)
    {
        Kind = kind;
    }

    private ReviewScope(ReviewScope source)
    {
        Kind = source.Kind;
        RemoteName = source.RemoteName;
        RemoteUrl = source.RemoteUrl;
        PushedRefs = source.PushedRefs;
        BaseRevision = source.BaseRevision;
        HeadRevision = source.HeadRevision;
        TargetPath = source.TargetPath;
        Source = source.Source;
        Quick = source.Quick;
        RecordsHistory = source.RecordsHistory;
    }

    /// <summary>
    /// Which kind of scope this is.
    /// </summary>
    public ScopeKind Kind { get; }

    /// <summary>Which entry point asked for a push review.</summary>
    public ReviewSource Source { get; private init; }

    /// <summary>Whether to review without running the build.</summary>
    public bool Quick { get; private init; }

    /// <summary>Whether a push review contributes to the review history.</summary>
    public bool RecordsHistory { get; private init; } = true;

    /// <summary>
    /// For a push: the name of the remote, as git gives it to the hook.
    /// </summary>
    public string RemoteName { get; private init; } = string.Empty;

    /// <summary>
    /// For a push: the address of the remote, as git gives it to the hook.
    /// </summary>
    public string RemoteUrl { get; private init; } = string.Empty;

    /// <summary>
    /// For a push: the ref lines git gave the hook.
    /// </summary>
    public PushedRefs PushedRefs { get; private init; } = PushedRefs.None;

    /// <summary>
    /// For a range: the revision the change starts from.
    /// </summary>
    public string BaseRevision { get; private init; } = string.Empty;

    /// <summary>
    /// For a range: the revision the change ends at.
    /// </summary>
    public string HeadRevision { get; private init; } = string.Empty;

    /// <summary>
    /// For the whole of a folder: the folder or project file to review, as a full path; empty for the whole repository.
    /// </summary>
    public string TargetPath { get; private init; } = string.Empty;

    /// <summary>Supplies the entry point without changing what is under review.</summary>
    /// <param name="source">The entry point that asked for the review.</param>
    /// <returns>A copy of this scope that names the entry point.</returns>
    public ReviewScope WithSource(ReviewSource source)
    {
        return new ReviewScope(this) { Source = source };
    }

    /// <summary>Uses the same scope for a fix lookup without recording a review.</summary>
    /// <returns>A copy of this scope that does not contribute to the review history.</returns>
    public ReviewScope WithoutHistory()
    {
        return new ReviewScope(this) { RecordsHistory = false };
    }

    /// <summary>
    /// The refs of a push, with the remote they go to.
    /// </summary>
    /// <param name="remoteName">The name of the remote, as git gives it to the hook.</param>
    /// <param name="remoteUrl">The address of the remote, as git gives it to the hook.</param>
    /// <param name="pushedRefs">The ref lines git gave the hook.</param>
    /// <returns>The scope of the push.</returns>
    public static ReviewScope ForPush(string remoteName, string remoteUrl, PushedRefs pushedRefs)
    {
        return new ReviewScope(ScopeKind.Push) { RemoteName = remoteName, RemoteUrl = remoteUrl, PushedRefs = pushedRefs };
    }

    /// <summary>
    /// What is staged in the index, against HEAD.
    /// </summary>
    /// <param name="quick">Whether to review without running the build.</param>
    /// <returns>The scope of the staged content.</returns>
    public static ReviewScope ForStaged(bool quick = false)
    {
        return new ReviewScope(ScopeKind.Staged) { Quick = quick };
    }

    /// <summary>
    /// The difference between two revisions.
    /// </summary>
    /// <param name="baseRevision">The revision the change starts from.</param>
    /// <param name="headRevision">The revision the change ends at.</param>
    /// <returns>The scope of the range.</returns>
    public static ReviewScope ForRange(string baseRevision, string headRevision)
    {
        return new ReviewScope(ScopeKind.Range) { BaseRevision = baseRevision, HeadRevision = headRevision };
    }

    /// <summary>
    /// Everything the last commit holds under a folder, or under the folder of a project file, old code included. A
    /// target that is empty means the whole repository.
    /// </summary>
    /// <param name="targetPath">The folder or project file to review, as a full path; empty for the whole repository.</param>
    /// <returns>The scope of the whole folder.</returns>
    public static ReviewScope ForWholeFolder(string targetPath)
    {
        return new ReviewScope(ScopeKind.WholeFolder) { TargetPath = targetPath };
    }

    /// <summary>
    /// What the working folder changed and is not staged, against the active index: each changed file as it lies on disk.
    /// It is never quick and never contributes to the review history.
    /// </summary>
    /// <returns>The scope of the unstaged changes.</returns>
    public static ReviewScope ForUnstaged()
    {
        return new ReviewScope(ScopeKind.Unstaged) { RecordsHistory = false };
    }
}