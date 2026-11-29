using System;
using System.Collections.Generic;
using CF.App.Rules.Page;

namespace CF.App.Rules;

/// <summary>
/// Which rule is open. Another screen can send a person to one rule (it is brought into view, with a strip that says where from
/// when it is to be narrowed), and when the list is built again the rule that was open stays open, or the next one opens. It
/// reads and changes the screen's own model.
/// </summary>
internal sealed class RuleOpening
{
    private readonly RulesViewModel _model;
    private RulePageViewModel _narrowed;

    public RuleOpening(RulesViewModel model)
    {
        _model = model;
    }

    /// <summary>
    /// The rule whose page is open: the row selected in the list, or a rule that a search or the filter now hides, whose page stays open.
    /// </summary>
    public RuleListItemViewModel OpenItem
    {
        get
        {
            if(_model.SelectedItem != null)
                return _model.SelectedItem;

            return HiddenOpen;
        }
    }

    private RuleListItemViewModel HiddenOpen { get; set; }

    /// <summary>
    /// Whether a row is a rule: one of the team's, or one of .editorconfig.
    /// </summary>
    public static bool IsRuleRow(RuleListItemViewModel item)
    {
        return item is TeamRuleRowViewModel || item is FileRuleRowViewModel;
    }

    /// <summary>
    /// Shows the rule with this id: every filter and search is cleared, both groups are opened, the rule is chosen and, in one
    /// pane, its page opens. A rule of .editorconfig that is not read yet is not found, and nothing changes beyond the clearing.
    /// </summary>
    public void Reveal(string ruleId)
    {
        _model.ShowEveryRule();

        var row = FindRow(ruleId);

        if(row == null)
            return;

        _model.SelectedItem = row;
        _model.IsPageOpen = true;
    }

    /// <summary>
    /// Opens a team rule that another screen sends here to be narrowed: it is shown as <see cref="Reveal"/> shows it, the strip says where
    /// it came from, and one empty condition is added with its property picker open. Nothing is saved.
    /// </summary>
    public void Narrow(string ruleId, NarrowOrigin origin)
    {
        EndNarrowing();
        Reveal(ruleId);

        var page = _model.Team.PageOf(ruleId);

        if(page == null || !ReferenceEquals(_model.CurrentPage, page))
            return;

        _narrowed = page;
        page.BeginNarrowing(origin);
    }

    /// <summary>
    /// Takes the strip away from the rule that was sent here, once another page is the open one.
    /// </summary>
    public void EndNarrowingWhenLeft()
    {
        if(_narrowed != null && !ReferenceEquals(_model.CurrentPage, _narrowed))
            EndNarrowing();
    }

    /// <summary>
    /// The selection moved. A rule that is chosen is no longer hidden; the rule that was chosen stays open while a heading or a
    /// note is.
    /// </summary>
    public void SelectionChanged(RuleListItemViewModel oldValue, RuleListItemViewModel newValue)
    {
        if(IsRuleRow(newValue))
        {
            HiddenOpen = null;
        }
        else if(newValue != null && IsRuleRow(oldValue))
        {
            HiddenOpen = oldValue;
        }
    }

    /// <summary>
    /// The place of a row among the rows a rule can be opened from; -1 for no row.
    /// </summary>
    public int PositionOf(RuleListItemViewModel open)
    {
        if(open == null)
            return -1;

        return OpenableRows().IndexOf(open);
    }

    /// <summary>
    /// Keeps the rule that is open where it is, whatever the list now holds.
    /// </summary>
    public void KeepOpen()
    {
        var open = OpenItem;

        Keep(open, PositionOf(open));
    }

    /// <summary>
    /// Opens the first row the list shows when no rule is open (arriving at Rules, widening from one pane to two), and opens the next
    /// row, or the one before when it was the last, when the open rule is gone. A rule that a search or the filter hides stays open.
    /// The keyboard stays where it was.
    /// </summary>
    public void Keep(RuleListItemViewModel open, int position)
    {
        if(_model.IsOnePane || _model.IsDraftOpen || !_model.HasLoaded)
            return;

        var setup = _model.Setup;

        if(open == null && (setup.NeedsSetup || setup.IsStarting || (setup.StartedHere && _model.TeamRuleCount == 0)))
        {
            _model.NotifyOpenChanged();
            return;
        }

        var rows = OpenableRows();

        if(open != null && StillExists(open))
        {
            KeepExisting(open, rows);
            return;
        }

        HiddenOpen = null;

        if(rows.Count > 0)
            _model.SelectedItem = rows[Math.Clamp(Math.Max(position, 0), 0, rows.Count - 1)];

        _model.NotifyOpenChanged();
    }

    private void KeepExisting(RuleListItemViewModel open, List<RuleListItemViewModel> rows)
    {
        if(_model.SelectedItem != null)
            return;

        if(rows.Contains(open))
        {
            _model.SelectedItem = open;
            return;
        }

        HiddenOpen = open;
        _model.NotifyOpenChanged();
    }

    private void EndNarrowing()
    {
        if(_narrowed != null)
            _narrowed.Origin = null;

        _narrowed = null;
    }

    private bool StillExists(RuleListItemViewModel item)
    {
        if(item is TeamRuleRowViewModel team)
            return _model.Team.HasRow(team.Id);

        if(item is FileRuleRowViewModel file)
            return _model.FileRules.Holds(file);

        return true;
    }

    /// <summary>
    /// The rows a rule can be opened from, in the order of the list: the team's rules and those of .editorconfig.
    /// </summary>
    private List<RuleListItemViewModel> OpenableRows()
    {
        var rows = new List<RuleListItemViewModel>();

        foreach(var item in _model.Items)
        {
            if(IsRuleRow(item))
                rows.Add(item);
        }

        return rows;
    }

    private RuleListItemViewModel FindRow(string ruleId)
    {
        foreach(var item in _model.Items)
        {
            if(IsRule(item, ruleId))
                return item;
        }

        return null;
    }

    private static bool IsRule(RuleListItemViewModel item, string ruleId)
    {
        if(item is TeamRuleRowViewModel team)
            return team.Id == ruleId;

        return item is FileRuleRowViewModel file && file.Id == ruleId;
    }
}