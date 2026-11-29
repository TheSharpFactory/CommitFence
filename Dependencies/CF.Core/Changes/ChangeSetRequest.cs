using System.Collections.Generic;

namespace CF.Core.Changes;

/// <summary>
/// What a change set compares: what it is called, the tree before and the tree under review, the files that differ, and
/// the note that says what was found.
/// </summary>
public sealed class ChangeSetRequest
{
    /// <summary>What this is, such as the ref: used when the result says what was looked at.</summary>
    public string Label { get; init; }

    /// <summary>The tree before the change, as git names it.</summary>
    public string BeforeTree { get; init; }

    /// <summary>The tree under review, as git names it; empty when there is nothing to review.</summary>
    public string Tree { get; init; }

    /// <summary>The files that changed.</summary>
    public IReadOnlyList<ChangedFile> Files { get; init; }

    /// <summary>A line that says what was compared and what was found.</summary>
    public string Note { get; init; }
}