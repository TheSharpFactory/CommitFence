using System.Collections.Generic;

namespace CF.App.Review;

/// <summary>
/// What the comparison of the reviewed text with the copy on disk found.
/// </summary>
/// <param name="State">The state of the copy.</param>
/// <param name="Line">The line the code is on now: the finding's own line unless it was found on another. Meaningless when the code is
/// lost: the file then opens at its top.</param>
/// <param name="Disk">The lines of the copy on disk, trimmed, when the code was found on another line of it; nothing otherwise.</param>
/// <param name="Reason">Why the copy was not compared, when it was not; nothing otherwise.</param>
/// <param name="ChangedElsewhere">For a copy that is the same where the finding is: the file differs from the reviewed one, but not in these lines.</param>
internal sealed record SourceCopyAnswer(SourceCopyState State, int Line, IReadOnlyList<string> Disk = null, string Reason = null, bool ChangedElsewhere = false);