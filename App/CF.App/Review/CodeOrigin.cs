using System;

namespace CF.App.Review;

/// <summary>
/// Where the code of a finding comes from and how to open the copy on disk: what kind of review it was, the commit the lines are
/// of (a push or a folder), the time the working copy was reviewed (unstaged changes), the folder of the repository, the editor
/// that is found and the way to open a file at a line.
/// </summary>
internal sealed class CodeOrigin
{
    public CodeOrigin(CodeOriginParts parts)
    {
        Kind = parts.Kind;
        Commit = parts.Commit;
        RepositoryRoot = parts.RepositoryRoot;
        EditorName = parts.EditorName;
        OpenSource = parts.OpenSource;
    }

    public ReviewKind Kind { get; }

    /// <summary>
    /// The short id of the commit the reviewed lines are of; empty for the staged changes or when it is not known.
    /// </summary>
    public string Commit { get; }

    /// <summary>
    /// The local time, as hours and minutes, at which a review of the unstaged changes read the working copy; empty for every other
    /// kind of review and when the time is not known.
    /// </summary>
    public string ReviewedAt { get; init; } = string.Empty;

    public string RepositoryRoot { get; }

    /// <summary>
    /// The name of the editor that opens a file at a line, or nothing when none was found.
    /// </summary>
    public Func<string> EditorName { get; }

    public Action<string, int> OpenSource { get; }
}