using System;
using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Review;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// The count by rule of a folder review: a row for each rule with findings, the line above the rows, and the rule chosen. A click
/// on a row chooses its rule, or shows all again when it is the chosen one; the screen then shows the folder result again.
/// </summary>
internal sealed partial class ReviewRuleCountViewModel : ObservableObject
{
    private readonly ReviewViewModel _model;

    public ReviewRuleCountViewModel(ReviewViewModel model)
    {
        _model = model;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    public partial IReadOnlyList<RuleRowViewModel> Rows { get; set; } = new List<RuleRowViewModel>();

    [ObservableProperty]
    public partial string Head { get; set; } = string.Empty;

    /// <summary>
    /// The rule whose findings alone are shown; null when all are.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChosenRule))]
    public partial string ChosenRule { get; set; }

    [ObservableProperty]
    public partial string ShowAllText { get; set; } = string.Empty;

    /// <summary>
    /// The panel of a folder: the count by rule.
    /// </summary>
    public bool IsShown
    {
        get
        {
            return _model.IsFolderChosen && Rows.Count > 0;
        }
    }

    public bool HasChosenRule
    {
        get
        {
            return ChosenRule != null;
        }
    }

    /// <summary>
    /// A folder's state with a row for each rule with findings in its result, in the order the result counts them, and no rule chosen.
    /// The rows shown now stay as they are: the state may be of a review that is not on the page.
    /// </summary>
    public ReviewState Build(ReviewState state)
    {
        var result = state.Result;
        var counts = result.CountByRule();
        var most = LargestCount(counts);
        var hasBars = HasDifferentCounts(counts);
        var rows = new List<RuleRowViewModel>();

        foreach(var count in counts)
        {
            var isBlock = HasBlockingFinding(result, count.RuleId);
            var title = TitleOf(state.RuleInfos, count.RuleId);

            rows.Add(new RuleRowViewModel(new RuleRowParts
            {
                RuleId = count.RuleId,
                Title = title,
                Count = count.Count,
                IsBlock = isBlock,
                Fraction = (double)count.Count / most,
                HasBar = hasBars,
                Choose = Choose
            }));
        }

        return Mark(state with
        {
            RuleRows = rows,
            ChosenRule = null
        });
    }

    /// <summary>
    /// A folder's state with its rows marked for the rule chosen in it, or for all, and the line above them.
    /// </summary>
    public static ReviewState Mark(ReviewState state)
    {
        foreach(var row in state.RuleRows)
        {
            row.IsChosen = string.Equals(row.RuleId, state.ChosenRule, StringComparison.Ordinal);
            row.IsSteppedBack = state.ChosenRule != null && !row.IsChosen;
        }

        return state with
        {
            RulesHead = HeadText(state),
            ShowAllText = $"Show all {state.Result.Findings.Count}"
        };
    }

    /// <summary>
    /// Shows all findings again when a rule is chosen. Returns whether a rule was chosen.
    /// </summary>
    public bool ClearChoice()
    {
        if(ChosenRule == null)
            return false;

        ChosenRule = null;
        _model.ShowRuleChosen();

        return true;
    }

    /// <summary>
    /// Says that whether the panel shows may have changed, since the choice of the screen changed.
    /// </summary>
    public void RefreshShown()
    {
        OnPropertyChanged(nameof(IsShown));
    }

    [RelayCommand]
    private void Clear()
    {
        ClearChoice();
    }

    private void Choose(RuleRowViewModel row)
    {
        if(string.Equals(ChosenRule, row.RuleId, StringComparison.Ordinal))
        {
            ChosenRule = null;
        }
        else
        {
            ChosenRule = row.RuleId;
        }

        _model.ShowRuleChosen();
    }

    private static string HeadText(ReviewState state)
    {
        var count = state.RuleRows.Count;

        if(state.ChosenRule != null)
            return $"1 of {count} rules shown";

        if(count == 1)
            return "1 rule has findings";

        return $"{count} rules have findings";
    }

    private static int LargestCount(IReadOnlyList<RuleCount> counts)
    {
        if(counts.Count == 0)
            return 1;

        var most = counts[0].Count;

        foreach(var count in counts)
        {
            if(count.Count > most)
                most = count.Count;
        }

        return most;
    }

    private static bool HasDifferentCounts(IReadOnlyList<RuleCount> counts)
    {
        foreach(var count in counts)
        {
            if(count.Count != counts[0].Count)
                return true;
        }

        return false;
    }

    private static bool HasBlockingFinding(ReviewResult result, string ruleId)
    {
        foreach(var finding in result.Findings)
        {
            if(string.Equals(finding.RuleId, ruleId, StringComparison.Ordinal) && finding.Severity == Severity.Block)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The first title a finding of the rule gives, or the rule's id when none of them has one.
    /// </summary>
    private static string TitleOf(Dictionary<Finding, RuleInfo> rules, string ruleId)
    {
        foreach(var entry in rules)
        {
            if(string.Equals(entry.Key.RuleId, ruleId, StringComparison.Ordinal) && entry.Value.Title.Length > 0)
                return entry.Value.Title;
        }

        return ruleId;
    }
}