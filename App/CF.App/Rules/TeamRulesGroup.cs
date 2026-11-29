using System;
using System.Collections.Generic;
using CF.App.Rules.Page;
using CF.Core.Collections;
using CF.Core.Rules;

namespace CF.App.Rules;

/// <summary>
/// The first group of the list: the team's own rules, as the settings file holds them. It keeps a row and a page for each rule,
/// made once and kept while the app runs, and builds what the list shows of the group. It reads the screen's own model for the
/// search, the filter and the new rule being written.
/// </summary>
internal sealed class TeamRulesGroup
{
    private static string CustomName { get; } = "Custom";

    private static string CustomNote { get; } = "Written here, kept in commitfence.json";

    private readonly RulesViewModel _model;
    private readonly RuleCatalog _catalog;
    private readonly GroupNoteViewModel _setupNote;
    private readonly Dictionary<string, TeamRuleRowViewModel> _rows = new Dictionary<string, TeamRuleRowViewModel>(StringComparer.Ordinal);
    private readonly Dictionary<string, RulePageViewModel> _pages = new Dictionary<string, RulePageViewModel>(StringComparer.Ordinal);

    public TeamRulesGroup(RulesViewModel model, RulesParts parts)
    {
        _model = model;
        _catalog = parts.Catalog;
        _setupNote = new GroupNoteViewModel($"No commitfence.json in {parts.Folder.Name} yet.", false, model);
        Heading = new GroupHeadingViewModel(new GroupHeadingParts
        {
            Source = GroupSource.Custom,
            Name = CustomName,
            Note = CustomNote,
            SpokenSource = "written here",
            Changed = model.Rebuild
        });
    }

    /// <summary>
    /// The heading of the group in the list.
    /// </summary>
    public GroupHeadingViewModel Heading { get; }

    /// <summary>
    /// The rules the settings file holds, in its order.
    /// </summary>
    public IReadOnlyList<RuleDefinition> Definitions { get; private set; } = new List<RuleDefinition>();

    /// <summary>
    /// Takes in the rules the settings file holds now. The rows and pages follow when <see cref="UpdateRows"/> runs.
    /// </summary>
    public void Take(IReadOnlyList<RuleDefinition> definitions)
    {
        Definitions = definitions;
    }

    /// <summary>
    /// The rule with this id as the settings file holds it; nothing when there is none.
    /// </summary>
    public RuleDefinition DefinitionOf(string ruleId)
    {
        foreach(var rule in Definitions)
        {
            if(rule.Id == ruleId)
                return rule;
        }

        return null;
    }

    /// <summary>
    /// The id of the rule that follows the rule with this id; nothing when it is the last or is not there.
    /// </summary>
    public string IdAfter(string ruleId)
    {
        for(var i = 0; i < Definitions.Count - 1; i++)
        {
            if(Definitions[i].Id == ruleId)
                return Definitions[i + 1].Id;
        }

        return null;
    }

    /// <summary>
    /// Whether the group holds a row for the rule.
    /// </summary>
    public bool HasRow(string ruleId)
    {
        return _rows.ContainsKey(ruleId);
    }

    /// <summary>
    /// The row of a rule the group holds; nothing when there is none.
    /// </summary>
    public TeamRuleRowViewModel RowOf(string ruleId)
    {
        if(_rows.TryGetValue(ruleId, out var row))
            return row;

        return null;
    }

    /// <summary>
    /// The page of a rule the group holds; nothing when there is none.
    /// </summary>
    public RulePageViewModel PageOf(string ruleId)
    {
        if(_pages.TryGetValue(ruleId, out var page))
            return page;

        return null;
    }

    /// <summary>
    /// Whether the group holds this page.
    /// </summary>
    public bool HoldsPage(RulePageViewModel page)
    {
        return _pages.ContainsValue(page);
    }

    /// <summary>
    /// Makes the rows and pages follow the rules read: those of a rule that is gone are dropped, those that are there take its
    /// new state, and a rule that is new gets its own.
    /// </summary>
    public void UpdateRows()
    {
        RemoveStaleRows();

        foreach(var rule in Definitions)
        {
            if(_rows.TryGetValue(rule.Id, out var row))
            {
                row.Update(rule);
                _pages[rule.Id].Update(rule);
            }
            else
            {
                AddRow(rule);
            }
        }

        _model.RefreshBeside();
    }

    /// <summary>
    /// Tells each row whether its page stands beside it.
    /// </summary>
    public void MarkBeside(RuleListItemViewModel selected, bool onePane)
    {
        foreach(var row in _rows.Values)
        {
            row.PageIsBeside = !onePane && ReferenceEquals(row, selected);
        }
    }

    /// <summary>
    /// Marks the row of the rule whose id the new rule being written has taken; no row when it is null.
    /// </summary>
    public void MarkIdClash(string takenId)
    {
        foreach(var row in _rows.Values)
        {
            row.HasIdClash = takenId != null && row.Id == takenId;
        }
    }

    /// <summary>
    /// Tells the row and the page of a rule to read what the file says again: a change was refused.
    /// </summary>
    public void RefreshRow(string ruleId)
    {
        if(_rows.TryGetValue(ruleId, out var row))
            row.RefreshBindings();

        if(_pages.TryGetValue(ruleId, out var page))
            page.RefreshBindings();
    }

    /// <summary>
    /// While the setup writes the settings file no page can be saved.
    /// </summary>
    public void SetSetupWriting(bool writing)
    {
        foreach(var page in _pages.Values)
        {
            page.IsSetupWriting = writing;
        }
    }

    /// <summary>
    /// The number of the rules that pass one choice of the filter.
    /// </summary>
    public int CountPassing(RuleFilter filter)
    {
        var count = 0;

        foreach(var rule in Definitions)
        {
            if(RuleListFilter.Passes(filter, rule))
                count++;
        }

        return count;
    }

    /// <summary>
    /// Sets what the heading counts.
    /// </summary>
    public void UpdateHeading()
    {
        Heading.TotalCount = Definitions.Count;
        Heading.IsFiltered = _model.IsListFiltered;
    }

    /// <summary>
    /// The heading and, while it is open, what is under it: the new rule being written, the setup note or the words that say no
    /// rule passes, and the rules that pass the filter and match the search.
    /// </summary>
    public IEnumerable<RuleListItemViewModel> CreateItems()
    {
        var filter = _model.SelectedFilter.Filter;
        var shown = RulesShown(filter);
        var searching = _model.SearchText.Trim().Length > 0;
        var draftRow = _model.Draft.Row;
        var setup = _model.Setup;

        Heading.Count = shown.Count;
        yield return Heading;

        if(!Heading.IsExpanded)
            yield break;

        if(draftRow != null)
            yield return draftRow;

        if(setup.NeedsSetup || (setup.StartedHere && Definitions.Count == 0 && filter == RuleFilter.All && !searching))
        {
            yield return _setupNote;
        }
        else if(shown.Count == 0 && draftRow == null && !searching)
        {
            yield return new GroupNoteViewModel(RuleListFilter.EmptyGroupText(filter), filter != RuleFilter.All);
        }

        foreach(var rule in shown)
        {
            yield return _rows[rule.Id];
        }
    }

    private static int CompareById(RuleDefinition left, RuleDefinition right)
    {
        // The list is in the order of the ids as a person reads them, whatever their case.
        return string.Compare(left.Id, right.Id, StringComparison.OrdinalIgnoreCase);
    }

    private void RemoveStaleRows()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);

        foreach(var rule in Definitions)
        {
            ids.Add(rule.Id);
        }

        var stale = new List<string>();

        foreach(var id in _rows.Keys)
        {
            if(!ids.Contains(id))
                stale.Add(id);
        }

        foreach(var id in stale)
        {
            _rows.Remove(id);
            _pages.Remove(id);
        }
    }

    private void AddRow(RuleDefinition rule)
    {
        var row = new TeamRuleRowViewModel(rule, _catalog.LanguageName(rule.Language), _model);
        var page = new RulePageViewModel(_catalog, _model, rule.Id, rule) { IsSetupWriting = _model.Setup.IsStarting };
        var mark = new RowEditsMark(row, page);

        page.DirtyChanged += mark.Show;
        _rows[rule.Id] = row;
        _pages[rule.Id] = page;
    }

    /// <summary>
    /// The rules that pass the filter and match the search, in the order of their ids.
    /// </summary>
    private List<RuleDefinition> RulesShown(RuleFilter filter)
    {
        var shown = new List<RuleDefinition>();

        foreach(var rule in Definitions)
        {
            if(RuleListFilter.Passes(filter, rule) && RuleListFilter.MatchesSearch(rule, _model.SearchText))
                shown.Add(rule);
        }

        StableSort.Sort(shown, CompareById);

        return shown;
    }
}