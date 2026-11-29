using System;
using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// What a person does to the sentence of a rule page: adds a condition, a requirement or a path, and takes one away. The page keeps
/// the clauses; this part changes them and says so, so that the head and the list read the page again.
/// </summary>
internal sealed class RuleSentenceEdits
{
    private readonly RulePageViewModel _page;

    public RuleSentenceEdits(RulePageViewModel page)
    {
        _page = page;
    }

    /// <summary>
    /// Raised just before a condition or a path is removed by its × (or the Delete key), and after: the view keeps the control the
    /// keyboard goes to, which is the next one of the sentence, or the previous when the one removed was the last.
    /// </summary>
    public event Action<object> RemovalStarting;

    public event Action RemovalDone;

    /// <summary>
    /// Raised when the keyboard has to move to the add button of the require clause: the one remove button there was went with the
    /// requirement that was removed.
    /// </summary>
    public event Action RequireAddFocusRequested;

    /// <summary>
    /// Adds an empty condition to the where clause, its property picker open.
    /// </summary>
    public void AddCondition()
    {
        var condition = new ConditionViewModel(new ConditionParts
        {
            Page = _page,
            Clause = ClauseKind.Where,
            PropertyName = null,
            Comparison = Comparison.Is,
            Values = new List<string>()
        });

        _page.WhereFlow.Insert(_page.WhereFlow.Count - 1, condition);
        _page.RefreshPositions();
        _page.EditMade();
        new ConditionPickerOpening(condition).Post();
    }

    /// <summary>
    /// Adds an empty requirement to the require clause, its property picker open.
    /// </summary>
    public void AddRequirement()
    {
        var condition = new ConditionViewModel(new ConditionParts
        {
            Page = _page,
            Clause = ClauseKind.Require,
            PropertyName = null,
            Comparison = Comparison.Is,
            Values = new List<string>()
        })
        {
            IsJustAdded = true
        };

        _page.RequireFlow.Add(condition);
        _page.RefreshPositions();
        _page.EditMade();
        new ConditionPickerOpening(condition).Post();
    }

    /// <summary>
    /// Adds an empty path to the within clause, its picker open with the field focused.
    /// </summary>
    public void AddPath()
    {
        var path = new PathPieceViewModel(_page, string.Empty);

        _page.WithinFlow.Insert(_page.WithinFlow.Count - 1, path);
        _page.RefreshPaths();
        new PathPickerOpening(path).Post();
    }

    /// <summary>
    /// The other conditions of the clause a condition stands in that are on this property.
    /// </summary>
    public IReadOnlyList<ConditionViewModel> OtherConditionsOn(ConditionViewModel condition, string propertyName)
    {
        var clause = _page.WhereConditions();

        if(_page.RequireFlow.Contains(condition))
        {
            clause.Clear();
            clause.AddRange(_page.RequireFlow);
        }

        var others = new List<ConditionViewModel>();

        foreach(var other in clause)
        {
            if(!ReferenceEquals(other, condition) && other.PropertyName == propertyName)
                others.Add(other);
        }

        return others;
    }

    /// <summary>
    /// Takes a condition away. The last requirement of a rule that requires stays.
    /// </summary>
    public void RemoveCondition(ConditionViewModel condition)
    {
        if(_page.RequireFlow.Contains(condition) && _page.RequireFlow.Count <= 1)
            return;

        var wasRequirement = _page.RequireFlow.Remove(condition);

        _page.WhereFlow.Remove(condition);
        _page.RefreshPositions();
        _page.EditMade();

        if(wasRequirement && _page.RequireFlow.Count == 1 && RequireAddFocusRequested != null)
            RequireAddFocusRequested();
    }

    /// <summary>
    /// Takes a path away.
    /// </summary>
    public void RemovePath(PathPieceViewModel path)
    {
        _page.WithinFlow.Remove(path);
        _page.RefreshPaths();
        _page.EditMade();
    }

    /// <summary>
    /// Removes a condition or a path the person took away with its ×.
    /// </summary>
    public void RemoveByButton(object item)
    {
        if(RemovalStarting != null)
            RemovalStarting(item);

        if(item is ConditionViewModel condition)
        {
            RemoveCondition(condition);
        }
        else if(item is PathPieceViewModel path)
        {
            RemovePath(path);
        }

        if(RemovalDone != null)
            RemovalDone();
    }

    /// <summary>
    /// A path kept a new pattern.
    /// </summary>
    public void PathsChanged()
    {
        _page.RefreshPaths();
        _page.EditMade();
    }
}