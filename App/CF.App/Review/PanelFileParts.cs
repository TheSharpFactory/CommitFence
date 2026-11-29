using System;

namespace CF.App.Review;

/// <summary>
/// What one file of the Files panel is made of: its path, its group of findings, how it is shown, why it was not reviewed, and
/// whether it has findings of other rules.
/// </summary>
internal sealed class PanelFileParts
{
    public string Path { get; init; }

    public FileGroupViewModel Group { get; init; }

    public Action<FileGroupViewModel> Show { get; init; }

    public string NotReviewedReason { get; init; }

    public bool HasOtherRulesFindings { get; init; }
}