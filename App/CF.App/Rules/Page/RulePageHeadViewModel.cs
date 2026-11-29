using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules.Page;

/// <summary>
/// What the head of the page says about saving: the rule's id and what is wrong with it, whether there is anything the file does
/// not hold, what keeps Save from working and the line under the title that says so. It also keeps the edits that the pickers of
/// a path and of a range hold, which the page does not hold yet.
/// </summary>
internal sealed partial class RulePageHeadViewModel : ObservableObject
{
    private readonly RulePageViewModel _page;
    private readonly IRuleChanges _changes;

    public RulePageHeadViewModel(RulePageViewModel page, IRuleChanges changes)
    {
        _page = page;
        _changes = changes;
    }

    /// <summary>
    /// Raised when the reason in the line under the title is followed: the keyboard goes to the part of the page it is about.
    /// </summary>
    public event Action<object> BlockerFocusRequested;

    /// <summary>
    /// Raised when the suggested id was taken as the rule's id.
    /// </summary>
    public event Action<string> IdFixed;

    /// <summary>
    /// Whether a path is being edited in its picker and the page does not hold what is typed yet.
    /// </summary>
    public bool HasOpenDraft
    {
        get
        {
            foreach(var path in _page.Paths)
            {
                if(path.HasOpenDraft)
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Whether a picker holds an edit the page does not: a path being typed or the ends of a range.
    /// </summary>
    public bool HasPendingEdit
    {
        get
        {
            return HasOpenDraft || PendingRanges().Count > 0;
        }
    }

    /// <summary>
    /// Whether there is anything the file does not hold: edits of the sentence or the title, a rule that is new, or an edit that a
    /// picker still holds.
    /// </summary>
    public bool IsUnsaved
    {
        get
        {
            return _page.IsDirty || HasPendingEdit;
        }
    }

    /// <summary>
    /// Saved when nothing is open; Unsaved while there is a change and Save works; Cannot save whenever anything prevents saving, with
    /// Save off: a path being typed that is refused, a rule with no title, a sentence that is not finished or cannot be met.
    /// </summary>
    public SaveStateKind SaveState
    {
        get
        {
            if(!IsUnsaved)
                return SaveStateKind.Saved;

            if(HasLocalRefusal || SaveBlocker == null)
                return SaveStateKind.Unsaved;

            return SaveStateKind.CannotSave;
        }
    }

    /// <summary>
    /// Whether something that the page holds is refused on its own, so that the refusal is said where it is: the id, a path, a
    /// conflict or a range.
    /// </summary>
    public bool HasLocalRefusal
    {
        get
        {
            if(HasIdProblem || _page.Reasons.PathWithInvalidDraft() != null || _page.Reasons.InvalidPath() != null)
                return true;

            if(_page.Reasons.ConflictedCondition() != null)
                return true;

            return RangeWithProblem() != null;
        }
    }

    public string IdProblem
    {
        get
        {
            if(!_page.IsDraft)
                return null;

            return _changes.NewRuleIdProblem(_page.Id);
        }
    }

    public bool HasIdProblem
    {
        get
        {
            return IdProblem != null;
        }
    }

    public string IdStatus
    {
        get
        {
            if(HasIdProblem)
                return "invalid";

            return string.Empty;
        }
    }

    public string IdLine
    {
        get
        {
            var problem = IdProblem;

            if(problem == null)
                return "The ID can be changed until the rule is saved.";

            return problem;
        }
    }

    public string SuggestedId
    {
        get
        {
            if(!_page.IsDraft)
                return null;

            return _changes.SuggestedRuleId(_page.Id);
        }
    }

    public string IdFixLabel
    {
        get
        {
            var id = SuggestedId;

            if(id == null)
                return null;

            return $"Use {id}";
        }
    }

    public string IdFixDescription
    {
        get
        {
            if(!_page.IsDraft)
                return null;

            var taken = _changes.TakenRule(_page.Id);

            if(taken == null)
                return null;

            return taken.Title;
        }
    }

    public string SaveButtonHelp
    {
        get
        {
            var blocker = SaveBlocker;

            if(blocker == null)
                return null;

            return $"{blocker} Press Save rule to go there.";
        }
    }

    /// <summary>
    /// Why Save is unavailable, or null when the draft can be saved.
    /// </summary>
    public string SaveBlocker
    {
        get
        {
            var idProblem = IdProblem;

            if(idProblem != null)
                return idProblem;

            var draft = _page.Reasons.PathWithInvalidDraft();

            if(draft != null)
                return $"Path {draft.FieldText.Trim()}: {draft.Problem}";

            var range = RangeWithProblem();

            if(range != null)
                return $"Range of {range.PropertyWords}: {range.ComparisonPicker.PendingProblem}";

            if(_page.Reasons.InvalidReason != null)
                return _page.Reasons.InvalidSpokenName;

            if(_page.Title.Trim().Length == 0)
                return "Name the rule to save it.";

            if(!_page.IsComplete)
                return "Finish the sentence to save it.";

            if(_page.IsSetupWriting)
                return "commitfence.json is being written. Save works again in a moment.";

            return null;
        }
    }

    /// <summary>
    /// The part of the page the reason is about, so that the keyboard can go there: the path or the condition at fault, or nothing
    /// for the title and for a sentence that is not finished.
    /// </summary>
    public object SaveBlockerTarget
    {
        get
        {
            if(HasIdProblem)
                return _page;

            var reasons = _page.Reasons;
            var draft = reasons.PathWithInvalidDraft();

            if(draft != null)
                return draft;

            var range = RangeWithProblem();

            if(range != null)
                return range;

            var path = reasons.InvalidPath();

            if(path != null)
                return path;

            var condition = reasons.InvalidCondition();

            if(condition == null)
                condition = reasons.ConflictedCondition();

            if(condition != null)
                return condition;

            if(!_page.HasTitle)
                return null;

            return reasons.IncompleteCondition();
        }
    }

    public bool IsSavedState
    {
        get
        {
            return SaveState == SaveStateKind.Saved;
        }
    }

    public bool IsUnsavedState
    {
        get
        {
            return SaveState == SaveStateKind.Unsaved;
        }
    }

    public bool IsCannotSaveState
    {
        get
        {
            return SaveState == SaveStateKind.CannotSave;
        }
    }

    public string SaveStateWord
    {
        get
        {
            switch(SaveState)
            {
                case SaveStateKind.Saved:
                    return "Saved";
                case SaveStateKind.Unsaved:
                    return "Unsaved";
                case SaveStateKind.CannotSave:
                    return "Cannot save";
                default:
                    throw new InvalidOperationException("Unknown save state.");
            }
        }
    }

    public string SaveStateSpoken
    {
        get
        {
            if(IsUnsaved)
                return "Unsaved changes";

            return "Saved";
        }
    }

    /// <summary>
    /// The line under the title: when the rule was saved, what changed, or why it cannot be saved. It is one line and never empty.
    /// </summary>
    public string HeadLine
    {
        get
        {
            if(_page.IsDraft)
                return "Save adds it to commitfence.json. Until then it checks nothing.";

            var saved = _changes.SavedWhen(_page.Id);

            switch(SaveState)
            {
                case SaveStateKind.Saved:
                    return SavedLine(saved);
                case SaveStateKind.CannotSave:
                    return _page.Reasons.SaveSummary;
                default:
                    return UnsavedLine(saved);
            }
        }
    }

    public bool HeadLineShowsFile
    {
        get
        {
            return _page.IsDraft || IsSavedState;
        }
    }

    public bool HeadLineShowsPen
    {
        get
        {
            return IsUnsavedState && !_page.IsDraft;
        }
    }

    public bool HeadLineIsBad
    {
        get
        {
            return IsCannotSaveState && !_page.IsDraft;
        }
    }

    /// <summary>
    /// The whole reason, for Save's description and its tip; empty while Save works.
    /// </summary>
    public string SaveBlockerText
    {
        get
        {
            if(!IsUnsaved || HasLocalRefusal)
                return string.Empty;

            var blocker = SaveBlocker;

            if(blocker == null)
                return string.Empty;

            return blocker;
        }
    }

    /// <summary>
    /// The conditions whose range picker is open holding ends that the condition does not hold yet.
    /// </summary>
    public List<ConditionViewModel> PendingRanges()
    {
        var ranges = new List<ConditionViewModel>();

        foreach(var condition in _page.AllConditions())
        {
            if(condition.ComparisonPicker.HasPendingChange)
                ranges.Add(condition);
        }

        return ranges;
    }

    /// <summary>
    /// The first range being edited whose ends the picker refuses.
    /// </summary>
    public ConditionViewModel RangeWithProblem()
    {
        foreach(var range in PendingRanges())
        {
            if(range.ComparisonPicker.PendingProblem != null)
                return range;
        }

        return null;
    }

    /// <summary>
    /// Keeps the path drafts and the range edits the pickers hold. False when one is refused: its picker stays open with its reason.
    /// </summary>
    public bool CommitOpenDrafts()
    {
        var drafts = new List<PathPieceViewModel>();

        foreach(var path in _page.Paths)
        {
            if(path.HasOpenDraft)
                drafts.Add(path);
        }

        foreach(var path in drafts)
        {
            if(!path.Commit())
                return false;
        }

        foreach(var range in PendingRanges())
        {
            if(!range.ComparisonPicker.CommitRange())
                return false;
        }

        return true;
    }

    /// <summary>
    /// Closes the pickers that are open without keeping what they hold.
    /// </summary>
    public void CancelOpenPickers()
    {
        var open = new List<PathPieceViewModel>();

        foreach(var path in _page.Paths)
        {
            if(path.IsOpen)
                open.Add(path);
        }

        foreach(var path in open)
        {
            path.Cancel();
        }

        foreach(var range in PendingRanges())
        {
            range.ComparisonPicker.Escape();
        }
    }

    /// <summary>
    /// A picker of a path was opened, typed in or closed: the head says "Unsaved" as soon as there is a draft.
    /// </summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(IdProblem));
        OnPropertyChanged(nameof(HasIdProblem));
        OnPropertyChanged(nameof(IdLine));
        OnPropertyChanged(nameof(IdFixLabel));
        OnPropertyChanged(nameof(IdFixDescription));
        OnPropertyChanged(nameof(SaveButtonHelp));
        OnPropertyChanged(nameof(IdStatus));
        OnPropertyChanged(nameof(HasOpenDraft));
        OnPropertyChanged(nameof(HasPendingEdit));
        OnPropertyChanged(nameof(IsUnsaved));
        OnPropertyChanged(nameof(SaveState));
        OnPropertyChanged(nameof(IsSavedState));
        OnPropertyChanged(nameof(IsUnsavedState));
        OnPropertyChanged(nameof(IsCannotSaveState));
        OnPropertyChanged(nameof(SaveStateWord));
        OnPropertyChanged(nameof(SaveStateSpoken));
        OnPropertyChanged(nameof(HeadLine));
        OnPropertyChanged(nameof(HeadLineIsBad));
        OnPropertyChanged(nameof(HeadLineShowsPen));
        OnPropertyChanged(nameof(HeadLineShowsFile));
        OnPropertyChanged(nameof(SaveBlocker));
        OnPropertyChanged(nameof(SaveBlockerText));
    }

    /// <summary>
    /// Sends the keyboard to the part of the page the reason in the head is about.
    /// </summary>
    [RelayCommand]
    public void GoToBlocker()
    {
        RequestFocus(SaveBlockerTarget);
    }

    /// <summary>
    /// Asks the view to put the keyboard on a part of the page: the one the reason is about, or the page itself for the id.
    /// </summary>
    public void RequestFocus(object target)
    {
        if(BlockerFocusRequested != null)
            BlockerFocusRequested(target);
    }

    [RelayCommand]
    private void UseSuggestedId()
    {
        var id = SuggestedId;

        if(id == null)
            return;

        _page.Id = id;

        if(IdFixed != null)
            IdFixed(id);
    }

    private static string SavedLine(string saved)
    {
        if(saved == null)
            return "Kept in commitfence.json.";

        return $"Kept in commitfence.json, saved {saved}.";
    }

    private static string UnsavedLine(string saved)
    {
        if(saved == null)
            return "Changed since it was saved. Save writes it to commitfence.json.";

        return $"Changed since it was saved {saved}. Save writes it to commitfence.json.";
    }
}