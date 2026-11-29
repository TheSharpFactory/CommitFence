using System;

namespace CF.App.Review;

/// <summary>
/// What cutting the lines around a finding needs: the file's text, the finding's line, whether the finding blocks, the number
/// of each line on disk, and the head of the first column of numbers.
/// </summary>
internal sealed class CodeCutRequest
{
    /// <summary>The text of the file as the review read it.</summary>
    public string Content { get; init; }

    /// <summary>The line of the finding.</summary>
    public int Line { get; init; }

    /// <summary>Whether the finding blocks.</summary>
    public bool IsBlock { get; init; }

    /// <summary>
    /// The number each line has on the copy on disk, or nothing for a line that is no longer there; given only when the code was
    /// found on another line there and the box shows two number columns.
    /// </summary>
    public Func<int, int?> DiskNumber { get; init; }

    /// <summary>The word over the first number column, which a screen reader says before the number.</summary>
    public string NumberHead { get; init; } = string.Empty;
}