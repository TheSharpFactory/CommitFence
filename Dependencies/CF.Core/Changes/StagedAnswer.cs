namespace CF.Core.Changes;

/// <summary>
/// What the index holds now, before a review of it: how many files are staged, how many have changes that are not staged, and the
/// plain reason when git cannot say.
/// </summary>
public sealed class StagedAnswer
{
    private StagedAnswer(IReadOnlyList<string> staged, int unstagedCount, bool stagedFileHasUnstagedChanges, bool hasCommit, string reason)
    {
        Staged = staged;
        UnstagedCount = unstagedCount;
        StagedFileHasUnstagedChanges = stagedFileHasUnstagedChanges;
        HasCommit = hasCommit;
        Reason = reason;
    }

    /// <summary>The staged files, from the top of the repository.</summary>
    public IReadOnlyList<string> Staged { get; }

    /// <summary>How many files have changes that are not staged.</summary>
    public int UnstagedCount { get; }

    /// <summary>Whether a staged file has further changes that are not staged.</summary>
    public bool StagedFileHasUnstagedChanges { get; }

    /// <summary>Whether the repository has a commit: the staged changes are against it, or against nothing when it has none.</summary>
    public bool HasCommit { get; }

    /// <summary>Why git could not say, or empty.</summary>
    public string Reason { get; }

    /// <summary>Whether nothing is staged and git could say so.</summary>
    public bool NothingStaged
    {
        get { return Reason.Length == 0 && Staged.Count == 0; }
    }

    /// <summary>The answer when git could say.</summary>
    public static StagedAnswer Of(IReadOnlyList<string> staged, int unstagedCount, bool stagedFileHasUnstagedChanges, bool hasCommit)
    {
        return new StagedAnswer(staged, unstagedCount, stagedFileHasUnstagedChanges, hasCommit, string.Empty);
    }

    /// <summary>The answer when git could not say.</summary>
    public static StagedAnswer Unknown(string reason)
    {
        return new StagedAnswer(new List<string>(), 0, false, true, reason);
    }
}
