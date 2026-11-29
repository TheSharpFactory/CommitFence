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

    /// <summary>Keeps what the page shows for a kind of review that is no longer chosen.</summary>
    public void Save(ReviewKind kind, ReviewState state)
    {
        if(kind == ReviewKind.Folder)
        {
            _folder = state;
        }
        else if(kind == ReviewKind.Staged)
        {
            _staged = state;
        }
        else
        {
            _push = state;
        }
    }

    /// <summary>What the page showed for a kind of review; null when nothing was kept for it.</summary>
    public ReviewState Of(ReviewKind kind)
    {
        if(kind == ReviewKind.Folder)
            return _folder;

        return kind == ReviewKind.Staged ? _staged : _push;
    }

    /// <summary>Whether one of the kept results contains this judgment.</summary>
    public bool Holds(StructureJudgment judgment)
    {
        return Matches(ResultOf(_push), judgment) || Matches(ResultOf(_staged), judgment) || Matches(ResultOf(_folder), judgment);
    }

    /// <summary>The kind of review whose kept result contains this judgment: the push first, then the staged changes, else the folder.</summary>
    public ReviewKind KindHolding(StructureJudgment judgment)
    {
        if(Matches(ResultOf(_push), judgment))
            return ReviewKind.Push;

        return Matches(ResultOf(_staged), judgment) ? ReviewKind.Staged : ReviewKind.Folder;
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
            CleanPushLine = string.Empty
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
            default:
                return ReviewVerdicts.Starting();
        }
    }

    private static ReviewResult ResultOf(ReviewState state)
    {
        if(state == null)
            return null;

        return state.Result;
    }
}