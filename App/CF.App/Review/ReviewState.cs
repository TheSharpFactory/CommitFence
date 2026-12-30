using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// What the page showed for one kind of review, kept while the program runs so that moving the choice back shows it again. It holds
/// the page's live objects, not copies: a state made from another one shares them, and states are never compared by value.
/// </summary>
internal sealed record ReviewState
{
    public required VerdictViewModel Verdict { get; init; }

    public required bool HasResult { get; init; }

    public required IReadOnlyList<FileGroupViewModel> FileGroups { get; init; }

    public required ReviewPanelViewModel Panel { get; init; }

    public required string FilesLine { get; init; }

    public required IReadOnlyList<RuleRowViewModel> RuleRows { get; init; }

    public required string RulesHead { get; init; }

    public required string ChosenRule { get; init; }

    public required string ShowAllText { get; init; }

    public required ReviewResult Result { get; init; }

    public required Dictionary<Finding, RuleInfo> RuleInfos { get; init; }

    public required string ResultTarget { get; init; }

    public required string ResultLabel { get; init; }

    public required ReviewReasonsViewModel Reasons { get; init; }

    public required string CleanPushLine { get; init; }

    /// <summary>
    /// The banner of this kind's last run: a settings file that cannot be used, or a failure nobody expected; null when there is none.
    /// Only the unstaged review keeps it when the choice moves (see ReviewStates.Save), so that a run of it that ends after the choice
    /// moved shows its banner when it is chosen again; the other kinds drop theirs.
    /// </summary>
    public string BannerText { get; init; }

    /// <summary>Whether that banner offers to open the settings file.</summary>
    public bool BannerOffersSettingsFile { get; init; }
}