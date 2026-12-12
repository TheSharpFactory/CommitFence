using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// What the page showed for each kind of review while another kind is chosen, kept while the program runs so that moving the
/// choice back shows it again.
/// </summary>
internal sealed class ReviewStates
{
    private ReviewState _push;
    private ReviewState _staged;
    private ReviewState _folder;
    private ReviewState _unstaged;

    /// <summary>The heading of the unstaged review before its first run: the scope, as the choice names it.</summary>
    public static string UnstagedBlankHeading { get; } = "Unstaged changes";

    /// <summary>The line under that heading: that they are not reviewed yet, what the unstaged review looks at, and when to run it.</summary>
    public static string UnstagedBlankLead { get; } = "Not reviewed yet. CommitFence checks unstaged edits and reviews new files in full before you git add.";

    /// <summary>The words of that line drawn in the code face.</summary>
    public static string UnstagedBlankCode { get; } = "git add";

    /// <summary>
    /// Keeps what the page shows for a kind of review that is no longer chosen. Only the unstaged review keeps its banner, so that an
    /// error of a run that ended after the choice moved waits for it; the push, the staged changes and a folder drop theirs, as a
    /// banner of theirs always cleared when the choice moved.
    /// </summary>
    public void Save(ReviewKind kind, ReviewState state)
    {
        switch(kind)
        {
            case ReviewKind.Push:
                _push = WithoutBanner(state);
                break;
            case ReviewKind.Staged:
                _staged = WithoutBanner(state);
                break;
            case ReviewKind.Folder:
                _folder = WithoutBanner(state);
                break;
            case ReviewKind.Unstaged:
                _unstaged = state;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    /// <summary>What the page showed for a kind of review; null when nothing was kept for it.</summary>
    public ReviewState Of(ReviewKind kind)
    {
        switch(kind)
        {
            case ReviewKind.Push:
                return _push;
            case ReviewKind.Staged:
                return _staged;
            case ReviewKind.Folder:
                return _folder;
            case ReviewKind.Unstaged:
                return _unstaged;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    /// <summary>Whether one of the kept results contains this judgment.</summary>
    public bool Holds(StructureJudgment judgment)
    {
        var inChanges = Matches(ResultOf(_push), judgment) || Matches(ResultOf(_staged), judgment);

        return inChanges || Matches(ResultOf(_folder), judgment) || Matches(ResultOf(_unstaged), judgment);
    }

    /// <summary>
    /// The kind of review whose kept result contains this judgment: the push first, then the staged changes, the folder and the
    /// unstaged changes; the folder when none holds it.
    /// </summary>
    public ReviewKind KindHolding(StructureJudgment judgment)
    {
        if(Matches(ResultOf(_push), judgment))
            return ReviewKind.Push;

        if(Matches(ResultOf(_staged), judgment))
            return ReviewKind.Staged;

        if(Matches(ResultOf(_folder), judgment))
            return ReviewKind.Folder;

        return Matches(ResultOf(_unstaged), judgment) ? ReviewKind.Unstaged : ReviewKind.Folder;
    }

    public static bool Matches(ReviewResult result, StructureJudgment judgment)
    {
        var held = result == null ? null : result.StructureJudgment;

        return held != null && held.EndedAt == judgment.EndedAt &&
            held.Folder == judgment.Folder && held.Breaches.SequenceEqual(judgment.Breaches);
    }

    /// <summary>
    /// What the page shows for a kind of review before it has a result.
    /// </summary>
    public static ReviewState Blank(ReviewKind kind)
    {
        return new ReviewState
        {
            Verdict = BlankVerdict(kind),
            HasResult = false,
            FileGroups = new List<FileGroupViewModel>(),
            Panel = ReviewPanelViewModel.None(),
            FilesLine = string.Empty,
            OpenAllText = "Open all",
            RuleRows = new List<RuleRowViewModel>(),
            RulesHead = string.Empty,
            ChosenRule = null,
            ShowAllText = string.Empty,
            Result = null,
            RuleInfos = new Dictionary<Finding, RuleInfo>(),
            ResultTarget = string.Empty,
            ResultLabel = string.Empty,
            Reasons = ReviewReasonsViewModel.None(),
            CleanPushLine = string.Empty,
            BannerText = null,
            BannerOffersSettingsFile = false
        };
    }

    /// <summary>
    /// The same state with no banner.
    /// </summary>
    private static ReviewState WithoutBanner(ReviewState state)
    {
        if(state.BannerText == null)
            return state;

        return new ReviewState
        {
            Verdict = state.Verdict,
            HasResult = state.HasResult,
            FileGroups = state.FileGroups,
            Panel = state.Panel,
            FilesLine = state.FilesLine,
            OpenAllText = state.OpenAllText,
            RuleRows = state.RuleRows,
            RulesHead = state.RulesHead,
            ChosenRule = state.ChosenRule,
            ShowAllText = state.ShowAllText,
            Result = state.Result,
            RuleInfos = state.RuleInfos,
            ResultTarget = state.ResultTarget,
            ResultLabel = state.ResultLabel,
            Reasons = state.Reasons,
            CleanPushLine = state.CleanPushLine,
            BannerText = null,
            BannerOffersSettingsFile = false
        };
    }

    private static VerdictViewModel BlankVerdict(ReviewKind kind)
    {
        switch(kind)
        {
            case ReviewKind.Folder:
                return ReviewVerdicts.NoFolderYet();
            case ReviewKind.Staged:
                return VerdictViewModel.Blank(VerdictKind.NoReview, "No review yet", "Review the staged changes to see what the next commit would meet.");
            case ReviewKind.Unstaged:
                return UnstagedBlankVerdict();
            case ReviewKind.Push:
                return ReviewVerdicts.Starting();
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    private static VerdictViewModel UnstagedBlankVerdict()
    {
        return new VerdictViewModel(new VerdictParts
        {
            Kind = VerdictKind.NoReview,
            Heading = UnstagedBlankHeading,
            Lead = UnstagedBlankLead,
            Counts = new List<CountPieceViewModel>(),
            Facts = new List<FactViewModel>()
        })
        {
            LeadCode = UnstagedBlankCode
        };
    }

    private static ReviewResult ResultOf(ReviewState state)
    {
        if(state == null)
            return null;

        return state.Result;
    }
}