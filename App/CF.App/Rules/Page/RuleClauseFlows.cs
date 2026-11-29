using System.Collections.Generic;
using System.Linq;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// The clauses of a rule page as the sentence draws them: the where, require and within flows with their add buttons in order,
/// the requirements kept aside while the rule forbids, and what the page says of conditions that cannot hold together.
/// </summary>
internal sealed class RuleClauseFlows
{
    private readonly RulePageViewModel _page;
    private readonly AddConditionItem _addItem;
    private readonly AddPathItem _addPathItem;
    private readonly EveryFileItem _everyFile = new EveryFileItem();
    private readonly AddRequirementItem _addRequirementItem;
    private List<ConditionViewModel> _stashedRequire = new List<ConditionViewModel>();

    public RuleClauseFlows(RulePageViewModel page)
    {
        _page = page;
        _addItem = new AddConditionItem(page);
        _addPathItem = new AddPathItem(page);
        _addRequirementItem = new AddRequirementItem(page);
    }

    /// <summary>The clauses of a new rule: no condition, every file, and one empty requirement.</summary>
    public void Start()
    {
        _page.WhereFlow.Add(_addItem);
        _page.WithinFlow.Add(_addPathItem);
        _page.RequireFlow.Add(new ConditionViewModel(new ConditionParts
        {
            Page = _page,
            Clause = ClauseKind.Require,
            PropertyName = null,
            Comparison = Comparison.Is,
            Values = new List<string>()
        }));
    }

    /// <summary>
    /// Fills the clauses and the paths from a rule.
    /// </summary>
    public void Fill(RuleDefinition rule)
    {
        _page.WhereFlow.Clear();
        foreach(var condition in ConditionRanges.Merge(rule.Where))
        {
            _page.WhereFlow.Add(new ConditionViewModel(new ConditionParts
            {
                Page = _page,
                Clause = ClauseKind.Where,
                PropertyName = condition.PropertyName,
                Comparison = condition.Comparison,
                Values = condition.Values,
                IsList = condition.IsList,
                IsRange = condition.IsRange
            }));
        }

        _page.WhereFlow.Add(_addItem);
        _page.RequireFlow.Clear();
        _stashedRequire = new List<ConditionViewModel>();
        if(!rule.Forbid)
            FillRequire(rule);

        _page.WithinFlow.Clear();
        foreach(var pattern in rule.Paths)
        {
            _page.WithinFlow.Add(new PathPieceViewModel(_page, pattern));
        }

        _page.WithinFlow.Add(_addPathItem);
    }

    /// <summary>
    /// Says which condition is first and which follow with "and", which can be removed, and puts the require and within flows in
    /// order.
    /// </summary>
    public void RefreshPositions()
    {
        var where = _page.WhereFlow.OfType<ConditionViewModel>().ToList();
        var requireFlow = _page.RequireFlow;

        for(var i = 0; i < where.Count; i++)
        {
            where[i].CanRemove = true;
            where[i].ShowsAnd = i < where.Count - 1;
        }

        for(var i = 0; i < requireFlow.Count; i++)
        {
            requireFlow[i].CanRemove = requireFlow.Count > 1;
            requireFlow[i].ShowsAnd = i < requireFlow.Count - 1;
        }

        _addItem.Text = where.Count == 0 ? "add a condition" : "and";
        SyncRequireItems();
        RefreshPaths();
    }

    /// <summary>
    /// Puts the within clause in order: the words "every file" while there is no path, the paths each followed by "or" but the last,
    /// then the add button.
    /// </summary>
    public void RefreshPaths()
    {
        var paths = _page.Paths;
        var wanted = new List<object>();

        if(paths.Count == 0)
            wanted.Add(_everyFile);

        wanted.AddRange(paths);
        wanted.Add(_addPathItem);
        if(!wanted.SequenceEqual(_page.WithinFlow))
        {
            _page.WithinFlow.Clear();
            foreach(var item in wanted)
            {
                _page.WithinFlow.Add(item);
            }
        }

        for(var i = 0; i < paths.Count; i++)
        {
            paths[i].ShowsOr = i < paths.Count - 1;
        }

        _addPathItem.Text = paths.Count == 0 ? "add a path" : "or";
        _addPathItem.SpokenName = paths.Count == 0 ? "Files: every file. Add a path" : "Add a path";
    }

    /// <summary>
    /// What was required is kept, out of sight, until the rule is saved: turning back brings it back.
    /// </summary>
    public void StashRequire()
    {
        _stashedRequire = _page.RequireFlow.ToList();
        _page.RequireFlow.Clear();
    }

    public void RestoreRequire()
    {
        _page.RequireFlow.Clear();
        foreach(var condition in _stashedRequire)
        {
            _page.RequireFlow.Add(condition);
        }

        _stashedRequire = new List<ConditionViewModel>();
        if(_page.RequireFlow.Count == 0)
        {
            _page.RequireFlow.Add(new ConditionViewModel(new ConditionParts
            {
                Page = _page,
                Clause = ClauseKind.Require,
                PropertyName = null,
                Comparison = Comparison.Is,
                Values = new List<string>()
            }));
        }
    }

    /// <summary>
    /// Marks the conditions that no code can meet together, so that their tokens are drawn invalid.
    /// </summary>
    public void MarkConflicts()
    {
        var conflicting = new HashSet<ConditionViewModel>();

        AddMembers(conflicting, ConditionConflicts.Find(_page.WhereFlow.OfType<ConditionViewModel>()));
        AddMembers(conflicting, ConditionConflicts.Find(_page.IsForbid ? new List<ConditionViewModel>() : _page.RequireFlow));

        foreach(var condition in _page.WhereFlow.OfType<ConditionViewModel>().Concat(_page.RequireFlow).Concat(_stashedRequire))
        {
            condition.IsConflicted = conflicting.Contains(condition);
        }
    }

    /// <summary>
    /// The reason under the clauses for conditions on one property that no code can meet: for a requirement, every artifact would
    /// break the rule; for a where condition, the rule would check none.
    /// </summary>
    public string ConflictText()
    {
        var where = ConditionConflicts.Find(_page.WhereFlow.OfType<ConditionViewModel>());

        if(where.Count > 0)
            return ConflictSentence(where[0], $"so no {_page.ArtifactWords} would match and the rule would never apply.");

        var require = ConditionConflicts.Find(_page.IsForbid ? new List<ConditionViewModel>() : _page.RequireFlow);

        if(require.Count > 0)
            return ConflictSentence(require[0], $"so every {_page.ArtifactWords} in these files would break the rule.");

        return null;
    }

    /// <summary>
    /// The reason under the clauses when a clause holds conditions on one property that the settings file cannot hold together.
    /// </summary>
    public string ShapeText()
    {
        var refusal = ClauseShape.Refusal(CompleteDrafts(_page.WhereFlow.OfType<ConditionViewModel>()), "require");

        if(refusal != null)
            return refusal;

        return ClauseShape.Refusal(CompleteDrafts(_page.IsForbid ? new List<ConditionViewModel>() : _page.RequireFlow), "where");
    }

    /// <summary>
    /// Whether every condition of a clause has its property and its value.
    /// </summary>
    public static bool AllComplete(IEnumerable<ConditionViewModel> conditions)
    {
        foreach(var condition in conditions)
        {
            if(!condition.IsComplete)
                return false;
        }

        return true;
    }

    public static List<ConditionDraft> CompleteDrafts(IEnumerable<ConditionViewModel> clause)
    {
        var drafts = new List<ConditionDraft>();

        foreach(var condition in clause)
        {
            if(condition.IsComplete && !condition.IsInvalid)
                drafts.AddRange(condition.ToDrafts());
        }

        return drafts;
    }

    private static void AddMembers(HashSet<ConditionViewModel> conflicting, IReadOnlyList<IReadOnlyList<ConditionViewModel>> groups)
    {
        foreach(var group in groups)
        {
            foreach(var condition in group)
            {
                conflicting.Add(condition);
            }
        }
    }

    private void FillRequire(RuleDefinition rule)
    {
        foreach(var condition in ConditionRanges.Merge(rule.Require))
        {
            _page.RequireFlow.Add(new ConditionViewModel(new ConditionParts
            {
                Page = _page,
                Clause = ClauseKind.Require,
                PropertyName = condition.PropertyName,
                Comparison = condition.Comparison,
                Values = condition.Values,
                IsList = condition.IsList,
                IsRange = condition.IsRange
            }));
        }

        if(_page.RequireFlow.Count == 0)
        {
            _page.RequireFlow.Add(new ConditionViewModel(new ConditionParts
            {
                Page = _page,
                Clause = ClauseKind.Require,
                PropertyName = null,
                Comparison = Comparison.Is,
                Values = new List<string>()
            }));
        }
    }

    /// <summary>
    /// Puts the require clause's flow in step with its conditions: they, then the add button. Nothing is rebuilt when it already is.
    /// </summary>
    private void SyncRequireItems()
    {
        var wanted = new List<object>(_page.RequireFlow);

        wanted.Add(_addRequirementItem);
        if(wanted.SequenceEqual(_page.RequireItems))
            return;

        _page.RequireItems.Clear();
        foreach(var item in wanted)
        {
            _page.RequireItems.Add(item);
        }
    }

    /// <summary>
    /// What the page says of conditions on one property that cannot hold together: what no artifact can have, and what follows from it.
    /// A range whose lower end is above its upper end says only what is known, and how to mend it.
    /// </summary>
    private string ConflictSentence(IReadOnlyList<ConditionViewModel> group, string consequence)
    {
        if(group.Count == 1 && group[0].IsRange)
            return $"\"{group[0].PropertyWords} is between {group[0].RangeLow} and {group[0].RangeHigh}\" cannot be met: the lower end is above the upper end. Change either number to save the rule.";

        return $"No {_page.ArtifactWords} can have {ConflictWords(group)}, {consequence}";
    }

    private static string ConflictWords(IReadOnlyList<ConditionViewModel> group)
    {
        var parts = new List<string>();

        foreach(var condition in group)
        {
            parts.Add(condition.ConflictPart);
        }

        return $"{group[0].PropertyWords} {string.Join(" and ", parts)}";
    }
}