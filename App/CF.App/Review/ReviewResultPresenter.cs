using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// Makes what the page shows of a run that ended: the files with their findings, the panel, the lines and the verdict of its kind of
/// review. It only builds the state; the screen shows it, or keeps it while another kind is chosen.
/// </summary>
internal sealed class ReviewResultPresenter
{
    private static string CleanLine { get; } = "No findings in the reviewed changes. Every file is in the Files panel.";

    private readonly ReviewFindingRows _rows;
    private readonly ReviewVerdicts _verdicts;
    private readonly Action _openDoctor;
    private readonly Action<FileGroupViewModel> _showFile;

    public ReviewResultPresenter(ReviewFindingRows rows, ReviewVerdicts verdicts, Action openDoctor, Action<FileGroupViewModel> showFile)
    {
        _rows = rows;
        _verdicts = verdicts;
        _openDoctor = openDoctor;
        _showFile = showFile;
    }

    /// <summary>
    /// The state of a run that came back with a result. What the code of its findings names, a commit or a time, is registered before
    /// the findings are made.
    /// </summary>
    /// <param name="ran">The outcome of the run, with its result.</param>
    /// <param name="target">The folder or project file a folder review was of, as a whole path; empty for the whole repository.</param>
    /// <param name="label">The name the picker gives that target.</param>
    /// <param name="rules">The count by rule, whose rows a folder result gets.</param>
    /// <returns>A new state, with no banner and no rule chosen.</returns>
    public ReviewState Present(ReviewRunOutcome ran, string target, string label, ReviewRuleCountViewModel rules)
    {
        switch(ran.Kind)
        {
            case ReviewKind.Push:
                return PresentPush(ran);
            case ReviewKind.Staged:
                return PresentStaged(ran);
            case ReviewKind.Folder:
                return PresentFolder(ran, target, label, rules);
            case ReviewKind.Unstaged:
                return PresentUnstaged(ran);
            default:
                throw new ArgumentOutOfRangeException(nameof(ran), ran.Kind, "Unknown kind of review.");
        }
    }

    /// <summary>
    /// A folder's state again for the rule chosen in it, or for all: the files and their tallies, the line above them, the verdict and
    /// its counts, the count by rule, and the panel, where every file stays listed, there or in the main list.
    /// </summary>
    public ReviewState Filter(ReviewState state, ReviewRuleCountViewModel rules)
    {
        var chosenRule = state.ChosenRule;
        var groups = _rows.BuildGroups(new FileGroupsRequest
        {
            Result = state.Result,
            Rules = state.RuleInfos,
            OnlyRule = chosenRule,
            Kind = ReviewKind.Folder
        });
        var panel = new ReviewPanelRows(state.Result, groups, _showFile);
        var filtered = ReviewRuleCountViewModel.Mark(state) with
        {
            FileGroups = groups,
            Panel = panel.Refresh(state.Panel.Clean, chosenRule),
            FilesLine = chosenRule == null ? ReviewFileRows.FilesWithFindingsLine(groups) : FilesOfRuleLine(groups, chosenRule)
        };

        return filtered with { Verdict = FolderVerdict(filtered, rules) };
    }

    /// <summary>
    /// The state of a run that came back with no result: what the page shows of its kind stays, with the verdict from before the run.
    /// A rule chosen or cleared during the run has already given the state the verdict of the files it lists, and that one stays.
    /// </summary>
    public static ReviewState Restore(ReviewState current, ReviewState prior)
    {
        if(string.CompareOrdinal(current.ChosenRule, prior.ChosenRule) != 0)
            return current;

        return current with { Verdict = prior.Verdict };
    }

    /// <summary>
    /// The state of a run that could not review: the restored state of its kind, with the banner that says why.
    /// </summary>
    public static ReviewState Refused(ReviewState current, ReviewState prior, string banner, bool offersSettingsFile)
    {
        return Restore(current, prior) with
        {
            BannerText = banner,
            BannerOffersSettingsFile = offersSettingsFile
        };
    }

    /// <summary>
    /// The state of a run that found no push: the result of an earlier run is gone, as on a first run.
    /// </summary>
    public static ReviewState NoPush(PushScopeAnswer scope)
    {
        return ReviewStates.Blank(ReviewKind.Push) with { Verdict = ReviewVerdicts.NoPush(scope) };
    }

    /// <summary>
    /// The words of the button that folds or opens every file: "Fold all" while one is open.
    /// </summary>
    public static string OpenAllTextOf(IReadOnlyList<FileGroupViewModel> groups)
    {
        return ReviewFindingRows.HasOpenGroup(groups) ? "Fold all" : "Open all";
    }

    private ReviewState PresentPush(ReviewRunOutcome ran)
    {
        var refs = ran.Scope.Scope == null ? null : ran.Scope.Scope.PushedRefs.Refs;
        var commit = refs != null && refs.Count > 0 ? refs[0].LocalObject : string.Empty;

        _rows.RememberCommit(ReviewKind.Push, commit);
        var state = WithFiles(ran);

        return state with { Verdict = _verdicts.Describe(ran.Result, ReviewFileRows.FilesOf(state.FileGroups)) };
    }

    private ReviewState PresentStaged(ReviewRunOutcome ran)
    {
        _rows.RememberCommit(ReviewKind.Staged, ran.Result.CommitReviewed);
        var state = WithFiles(ran);
        var files = ReviewFileRows.FilesOf(state.FileGroups);

        return state with { Verdict = _verdicts.DescribeStaged(ran.Result, files, ran.Staged, _rows.CommitOf(ReviewKind.Staged)) };
    }

    private ReviewState PresentFolder(ReviewRunOutcome ran, string target, string label, ReviewRuleCountViewModel rules)
    {
        _rows.RememberCommit(ReviewKind.Folder, ran.Result.CommitReviewed);
        var state = rules.Build(WithFiles(ran)) with
        {
            ResultTarget = target,
            ResultLabel = label
        };

        return state with { Verdict = FolderVerdict(state, rules) };
    }

    /// <summary>
    /// The time a review of the unstaged changes is shown is taken once: the code of its findings and its time fact name the same
    /// minute.
    /// </summary>
    private ReviewState PresentUnstaged(ReviewRunOutcome ran)
    {
        var reviewedAt = _verdicts.ReviewedNow();

        _rows.RememberReviewTime(ReviewKind.Unstaged, reviewedAt);

        return WithFiles(ran) with { Verdict = ReviewVerdicts.DescribeUnstaged(ran.Result, reviewedAt) };
    }

    /// <summary>
    /// What every kind of review shows of a result: its files, the panel, the lines and what could not be checked. The verdict is still
    /// the one from before a review; each kind describes its own.
    /// </summary>
    private ReviewState WithFiles(ReviewRunOutcome ran)
    {
        var result = ran.Result;
        var groups = _rows.BuildGroups(new FileGroupsRequest { Result = result, Rules = ran.Rules, Kind = ran.Kind });
        var panel = new ReviewPanelRows(result, groups, _showFile);

        return ReviewStates.Blank(ran.Kind) with
        {
            HasResult = true,
            Result = result,
            RuleInfos = ran.Rules,
            FileGroups = groups,
            Panel = panel.Build(ran.Kind, null),
            CleanPushLine = panel.AllClean ? CleanLine : string.Empty,
            FilesLine = ReviewFileRows.FilesWithFindingsLine(groups),
            Reasons = ReasonsOf(result, ran.Kind)
        };
    }

    /// <summary>
    /// What the review could not check. The unstaged review lists it in every outcome: a blocking finding keeps the blocking verdict
    /// even when files could not be checked, and the list still names those files.
    /// </summary>
    private ReviewReasonsViewModel ReasonsOf(ReviewResult result, ReviewKind kind)
    {
        if(kind == ReviewKind.Unstaged)
            return ReviewReasonsViewModel.OfUnstaged(result, _openDoctor);

        return ReviewReasonsViewModel.Of(result, _openDoctor);
    }

    private VerdictViewModel FolderVerdict(ReviewState state, ReviewRuleCountViewModel rules)
    {
        return _verdicts.DescribeFolder(new FolderVerdictRequest
        {
            Result = state.Result,
            FilesShown = ReviewFileRows.FilesOf(state.FileGroups),
            ChosenRule = state.ChosenRule,
            Label = state.ResultLabel,
            ClearRule = rules.ClearCommand
        });
    }

    private static string FilesOfRuleLine(List<FileGroupViewModel> groups, string rule)
    {
        var files = ReviewFileRows.FilesOf(groups);

        return $"{files} {(files == 1 ? "file" : "files")} with findings of {rule}, most findings first";
    }
}