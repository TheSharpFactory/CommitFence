using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Core.Services;

/// <summary>One line of a file of the last commit that sets a rule aside, with the lines around it.</summary>
public sealed class ExemptionEntry
{
    /// <summary>
    /// Creates the entry of the exemption on one line of one file.
    /// </summary>
    /// <param name="file">The path of the file in the repository, with forward slashes.</param>
    /// <param name="line">The line of the comment, directive or attribute, from 1.</param>
    public ExemptionEntry(string file, int line)
    {
        File = file;
        Line = line;
    }

    /// <summary>The path of the file in the repository, with forward slashes.</summary>
    public string File { get; init; }

    /// <summary>The line of the comment, directive or attribute, from 1.</summary>
    public int Line { get; init; }

    /// <summary>The rule it names; "all warnings" for a pragma that names none. Always set.</summary>
    public string RuleId { get; init; }

    /// <summary>The syntax the source uses.</summary>
    public ExemptionForm Form { get; init; }

    /// <summary>The reason as written, or null when there is none.</summary>
    public string Reason { get; init; }

    /// <summary>Whether the exemption is a finding of its own: an allow comment with no reason.</summary>
    public bool IsFinding { get; init; }

    /// <summary>
    /// Up to three lines before the exemption's line, that line, and up to three after, from the same commit; empty when
    /// the scan was made without them, never null.
    /// </summary>
    public IReadOnlyList<FileLine> Lines { get; init; }
}