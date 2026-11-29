using System.Collections.Generic;

namespace CF.Core.Ports;

/// <summary>
/// The files whose changes are staged, the files that have changes that are not staged (a new file git does not track counts), and
/// the files that are in both lists.
/// </summary>
public sealed record WorkingStatus
{
    /// <summary>
    /// Creates a working tree status snapshot.
    /// </summary>
    /// <param name="staged">Paths from the top of the repository with staged changes, written with forward slashes.</param>
    /// <param name="unstaged">Paths with changes that are not staged.</param>
    public WorkingStatus(IReadOnlyList<string> staged, IReadOnlyList<string> unstaged)
    {
        Staged = staged;
        Unstaged = unstaged;
    }

    /// <summary>Paths from the top of the repository with staged changes, written with forward slashes.</summary>
    public IReadOnlyList<string> Staged { get; init; }

    /// <summary>Paths with changes that are not staged.</summary>
    public IReadOnlyList<string> Unstaged { get; init; }

    /// <summary>
    /// Whether a staged file also has changes that are not staged.
    /// </summary>
    public bool StagedFileHasUnstagedChanges
    {
        get
        {
            foreach(var path in Staged)
            {
                foreach(var unstagedPath in Unstaged)
                {
                    if(string.CompareOrdinal(path, unstagedPath) == 0)
                        return true;
                }
            }

            return false;
        }
    }
}