using System.Collections.Generic;

namespace CF.App.Review;

/// <summary>
/// What the comparison of the reviewed text with the copy on disk found.
/// </summary>
internal sealed class SourceCopyAnswer
{
    /// <summary>The state of the copy.</summary>
    public SourceCopyState State { get; init; }

    /// <summary>
    /// The line the code is on now: the finding's own line unless it was found on another. Meaningless when the code is lost: the
    /// file then opens at its top.
    /// </summary>
    public int Line { get; init; }

    /// <summary>The lines of the copy on disk, trimmed, when the code was found on another line of it; nothing otherwise.</summary>
    public IReadOnlyList<string> Disk { get; init; }

    /// <summary>Why the copy was not compared, when it was not; nothing otherwise.</summary>
    public string Reason { get; init; }

    /// <summary>For a copy that is the same where the finding is: the file differs from the reviewed one, but not in these lines.</summary>
    public bool ChangedElsewhere { get; init; }
}