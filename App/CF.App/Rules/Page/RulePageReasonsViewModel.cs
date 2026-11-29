using System.Collections.Generic;
using CF.Core.Rules;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CF.App.Rules.Page;

/// <summary>
/// Where a refusal is said. The head says it in a few words ("Cannot save: the lines requirement cannot be met."); the whole
/// reason stands in red under the clause it is about, or in the picker that is open when the refusal comes from what is typed there.
/// It also finds the part of the sentence that is at fault.
/// </summary>
internal sealed class RulePageReasonsViewModel : ObservableObject
{
    private static string WhereClause { get; } = "Where";

    private static string RequireClause { get; } = "Require";

    private static string WithinClause { get; } = "Within";

    private readonly RulePageViewModel _page;

    public RulePageReasonsViewModel(RulePageViewModel page)
    {
        _page = page;
    }

    /// <summary>
    /// The first thing in the sentence that cannot be saved, in the words the page shows under the clauses: a path the picker would
    /// refuse, a property the artifact type does not have, or conditions on one property that no code can meet together. Nothing
    /// when the sentence is sound.
    /// </summary>
    public string InvalidReason
    {
        get
        {
            var path = InvalidPath();

            if(path != null)
                return path.InvalidText;

            var condition = InvalidCondition();

            if(condition != null)
                return condition.InvalidText;

            var conflict = _page.Flows.ConflictText();

            if(conflict != null)
                return conflict;

            return _page.Flows.ShapeText();
        }
    }

    public bool HasInvalidCondition
    {
        get
        {
            return InvalidReason != null;
        }
    }

    public string InvalidText
    {
        get
        {
            var reason = InvalidReason;

            if(reason == null)
                return string.Empty;

            return reason;
        }
    }

    /// <summary>
    /// The refusal as a screen reader says it: the clause it is about, then the reason, so that it is tied to its clause.
    /// </summary>
    public string InvalidSpokenName
    {
        get
        {
            var reason = InvalidReason;

            if(reason == null)
                return string.Empty;

            return $"{InvalidClauseWord} clause: {reason}";
        }
    }

    /// <summary>
    /// The clause the refusal is about: Within, Where or Require.
    /// </summary>
    public string InvalidClauseWord
    {
        get
        {
            if(InvalidPath() != null)
                return WithinClause;

            var condition = InvalidCondition();

            if(condition != null)
            {
                if(condition.IsWhereClause)
                    return WhereClause;

                return RequireClause;
            }

            var where = _page.WhereConditions();
            var inWhere = ConditionConflicts.Find(where).Count > 0
                || ClauseShape.Refusal(RuleClauseFlows.CompleteDrafts(where), "require") != null;

            if(inWhere)
                return WhereClause;

            return RequireClause;
        }
    }

    /// <summary>
    /// The refusal in a few words, for the line under the title. Empty while Save can work.
    /// </summary>
    public string SaveSummary
    {
        get
        {
            if(_page.Head.SaveBlocker == null)
                return string.Empty;

            var idProblem = _page.Head.IdProblem;

            if(idProblem != null)
                return $"Cannot save: {idProblem}";

            return $"Cannot save: {SaveSummaryClause()}.";
        }
    }

    /// <summary>
    /// The whole reason of a path that the settings file holds and the picker would refuse: under the within clause.
    /// </summary>
    public string WithinReason
    {
        get
        {
            return ReasonOf(WithinClause);
        }
    }

    /// <summary>
    /// The whole reason of a refused condition: under the where clause.
    /// </summary>
    public string WhereReason
    {
        get
        {
            return ReasonOf(WhereClause);
        }
    }

    /// <summary>
    /// The whole reason of a refused requirement: under the require clause.
    /// </summary>
    public string RequireReason
    {
        get
        {
            return ReasonOf(RequireClause);
        }
    }

    public bool HasWithinReason
    {
        get
        {
            return WithinReason != null;
        }
    }

    public bool HasWhereReason
    {
        get
        {
            return WhereReason != null;
        }
    }

    public bool HasRequireReason
    {
        get
        {
            return RequireReason != null;
        }
    }

    /// <summary>
    /// The first path whose picker is open on a pattern the page would refuse.
    /// </summary>
    public PathPieceViewModel PathWithInvalidDraft()
    {
        foreach(var path in _page.Paths)
        {
            if(path.HasInvalidDraft)
                return path;
        }

        return null;
    }

    /// <summary>
    /// The first path the page holds that the picker would refuse.
    /// </summary>
    public PathPieceViewModel InvalidPath()
    {
        foreach(var path in _page.Paths)
        {
            if(path.IsInvalid)
                return path;
        }

        return null;
    }

    /// <summary>
    /// The first condition or requirement that names a property the artifact type does not have.
    /// </summary>
    public ConditionViewModel InvalidCondition()
    {
        foreach(var condition in _page.AllConditions())
        {
            if(condition.IsInvalid)
                return condition;
        }

        return null;
    }

    /// <summary>
    /// The first condition or requirement that conflicts with another on the same property.
    /// </summary>
    public ConditionViewModel ConflictedCondition()
    {
        foreach(var condition in _page.AllConditions())
        {
            if(condition.IsConflicted)
                return condition;
        }

        return null;
    }

    /// <summary>
    /// The first condition or requirement that lacks a property or a value.
    /// </summary>
    public ConditionViewModel IncompleteCondition()
    {
        foreach(var condition in _page.AllConditions())
        {
            if(!condition.IsComplete)
                return condition;
        }

        return null;
    }

    /// <summary>
    /// What a refused condition says in its own picker.
    /// </summary>
    public string ReasonForCondition(ConditionViewModel condition)
    {
        if(!condition.IsConflicted && !condition.IsInvalid)
            return null;

        if(condition.IsWhereClause)
            return ReasonRaw(WhereClause);

        return ReasonRaw(RequireClause);
    }

    /// <summary>
    /// Tells the bindings to read the reasons again, and the pickers of the conditions to show theirs.
    /// </summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(SaveSummary));
        OnPropertyChanged(nameof(WithinReason));
        OnPropertyChanged(nameof(WhereReason));
        OnPropertyChanged(nameof(RequireReason));
        OnPropertyChanged(nameof(HasWithinReason));
        OnPropertyChanged(nameof(HasWhereReason));
        OnPropertyChanged(nameof(HasRequireReason));

        foreach(var condition in _page.AllConditions())
        {
            condition.ComparisonPicker.ReasonChanged();
        }
    }

    /// <summary>
    /// Tells the bindings to read the refusal of the sentence again.
    /// </summary>
    public void RefreshInvalid()
    {
        OnPropertyChanged(nameof(InvalidReason));
        OnPropertyChanged(nameof(HasInvalidCondition));
        OnPropertyChanged(nameof(InvalidText));
        OnPropertyChanged(nameof(InvalidSpokenName));
    }

    /// <summary>
    /// The whole reason of a clause, in the picker instead of under the clause while an open picker shows that same reason.
    /// </summary>
    private string ReasonOf(string clause)
    {
        if(PickerShowsReasonOf(clause))
            return null;

        return ReasonRaw(clause);
    }

    private string ReasonRaw(string clause)
    {
        var reason = InvalidReason;

        if(reason != null && InvalidClauseWord == clause)
            return reason;

        return null;
    }

    /// <summary>
    /// Whether an open picker of the clause carries the clause's reason: the path's picker while it holds the pattern the page refuses
    /// (what it shows is the reason of what is typed), or the comparison's picker of a refused condition. The property picker shows no
    /// reason, so opening it leaves the reason under its clause.
    /// </summary>
    private bool PickerShowsReasonOf(string clause)
    {
        if(clause == WithinClause)
            return PathPickerShowsItsReason();

        if(clause == WhereClause)
            return ComparisonPickerShowsItsReason(_page.WhereConditions());

        return ComparisonPickerShowsItsReason(_page.RequireFlow);
    }

    private bool PathPickerShowsItsReason()
    {
        foreach(var path in _page.Paths)
        {
            if(path.IsOpen && path.IsInvalid && path.Problem == path.InvalidText)
                return true;
        }

        return false;
    }

    private static bool ComparisonPickerShowsItsReason(IEnumerable<ConditionViewModel> conditions)
    {
        foreach(var condition in conditions)
        {
            if((condition.IsConflicted || condition.IsInvalid) && condition.ComparisonPicker.IsOpen)
                return true;
        }

        return false;
    }

    private string SaveSummaryClause()
    {
        if(PathWithInvalidDraft() != null)
            return "the path in within is not valid";

        var range = _page.Head.RangeWithProblem();

        if(range != null)
            return $"the range of {range.PropertyWords} is not valid";

        if(InvalidReason != null)
            return InvalidSummaryClause();

        if(_page.Title.Trim().Length == 0)
            return "the rule needs a title";

        if(_page.IsComplete)
            return "commitfence.json is being written";

        return "the sentence is not finished";
    }

    private string InvalidSummaryClause()
    {
        if(InvalidPath() != null)
            return "the path in within is not valid";

        var missing = InvalidCondition();

        if(missing != null)
            return $"the property {missing.PropertyWords} is not valid";

        var conflicted = ConflictedCondition();

        if(conflicted != null)
        {
            var kind = conflicted.IsWhereClause ? "condition" : "requirement";

            return $"the {conflicted.PropertyWords} {kind} cannot be met";
        }

        if(InvalidClauseWord == WhereClause)
            return "the where clause cannot be saved";

        return "the require clause cannot be saved";
    }
}