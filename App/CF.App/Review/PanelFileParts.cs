using System;

namespace CF.App.Review;

/// <summary>
/// What one file of the Files panel is made of: its path, its group of findings, how it is shown, why it was not reviewed and in
/// which words, whether it has findings of other rules, and whether it is new to git.
/// </summary>
internal sealed class PanelFileParts
{
    public string Path { get; init; }

    public FileGroupViewModel Group { get; init; }

    public Action<FileGroupViewModel> Show { get; init; }

    public string NotReviewedReason { get; init; }

    public bool HasOtherRulesFindings { get; init; }

    /// <summary>
    /// Whether the review of the unstaged changes found the file added: git does not track it, or it is intent-to-add.
    /// </summary>
    public bool IsNew { get; init; }

    /// <summary>
    /// Whether the list the row stands in holds a file new to git, so that every row keeps the column of the note "new".
    /// </summary>
    public bool ReservesStatus { get; init; }

    /// <summary>
    /// Whether a file that was not reviewed says "Not checked", as the review of the unstaged changes words it, rather than "Not
    /// reviewed".
    /// </summary>
    public bool SaysNotChecked { get; init; }
}