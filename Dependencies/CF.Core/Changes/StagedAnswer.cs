using System.Collections.Generic;

namespace CF.Core.Changes;

/// <summary>
/// What the index holds now, before a review of it: how many files are staged, how many have changes that are not staged, and the
/// plain reason when git cannot say.
/// </summary>
public sealed class StagedAnswer
{
    /// <summary>The staged files, from the top of the repository.</summary>
    public IReadOnlyList<string> Staged { get; init; }

    /// <summary>
    /// How many lines each staged file has, in the order of <see cref="Staged" />; empty when that was not read, which it is not for a
    /// large number of files.
    /// </summary>
    public IReadOnlyList<StagedFileSize> Sizes { get; init; } = System.Array.Empty<StagedFileSize>();

    /// <summary>The first files that have changes that are not staged, each said to be new or changed; empty when they were not read.</summary>
    public IReadOnlyList<UnstagedFile> UnstagedFiles { get; init; } = System.Array.Empty<UnstagedFile>();

    /// <summary>How many files have changes that are not staged.</summary>
    public int UnstagedCount { get; init; }

    /// <summary>Whether a staged file has further changes that are not staged.</summary>
    public bool StagedFileHasUnstagedChanges { get; init; }

    /// <summary>The short id of the last commit, which the staged changes are against; empty when the repository has no commit yet.</summary>
    public string HeadCommit { get; init; }

    /// <summary>Whether the repository has a commit: the staged changes are against it, or against nothing when it has none.</summary>
    public bool HasCommit
    {
        get { return HeadCommit.Length > 0; }
    }

    /// <summary>
    /// The tree git writes for the index now: it names the staged state, down to the content of each file, so two states with
    /// the same files and different content have different trees.
    /// </summary>
    public string IndexTree { get; init; } = string.Empty;

    /// <summary>The tree of the last commit, which a review of the staged changes compares the index with.</summary>
    public string BaseTree { get; init; } = string.Empty;

    /// <summary>Why git could not say, or empty.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>Whether nothing is staged and git could say so.</summary>
    public bool NothingStaged
    {
        get { return Reason.Length == 0 && Staged.Count == 0; }
    }

    /// <summary>The answer when git could not say.</summary>
    /// <param name="reason">Why git could not say.</param>
    /// <returns>An answer with no staged files and the reason.</returns>
    public static StagedAnswer Unknown(string reason)
    {
        return new StagedAnswer
        {
            Staged = new List<string>(),
            HeadCommit = string.Empty,
            Reason = reason
        };
    }
}