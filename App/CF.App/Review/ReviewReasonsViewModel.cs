using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Findings;
using CF.Core.Review;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// What a review could not check, as the list under the verdict: the first few reasons, and all of them once asked.
/// </summary>
internal sealed partial class ReviewReasonsViewModel : ObservableObject
{
    private static int ReasonsFirst { get; } = 5;

    public ReviewReasonsViewModel(IReadOnlyList<ReasonViewModel> all, string line)
    {
        All = all;
        Line = line;
    }

    /// <summary>Every reason, in the order the list gives them.</summary>
    public IReadOnlyList<ReasonViewModel> All { get; }

    /// <summary>The line above the list: how many reasons, and whether the build comes first.</summary>
    public string Line { get; }

    /// <summary>Whether every reason is listed, not only the first few.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanShowAll), nameof(Shown))]
    public partial bool AllShown { get; private set; }

    public bool HasAny
    {
        get { return All.Count > 0; }
    }

    public IReadOnlyList<ReasonViewModel> Shown
    {
        get
        {
            return AllShown ? All : All.Take(ReasonsFirst).ToList();
        }
    }

    public bool CanShowAll
    {
        get { return !AllShown && All.Count > ReasonsFirst; }
    }

    public string ShowAllText
    {
        get { return $"Show all {All.Count}"; }
    }

    /// <summary>
    /// What could not be reviewed, as a list under the verdict, as the body gives them.
    /// </summary>
    public static ReviewReasonsViewModel Of(ReviewResult result, Action openDoctor)
    {
        var entries = Unreviewed(result);
        var reasons = new List<ReasonViewModel>(entries.Count);

        for(var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];

            reasons.Add(ReasonViewModel.Parse(entry.What, entry.Reason, i == 0, openDoctor));
        }

        var line = reasons.Count == 0 ? string.Empty : (reasons.Count == 1 ? "1 reason" : $"{reasons.Count} reasons");

        return new ReviewReasonsViewModel(reasons, line);
    }

    private static List<Coverage> Unreviewed(ReviewResult result)
    {
        var entries = new List<Coverage>();

        if(result.Outcome != ReviewOutcome.Incomplete)
            return entries;

        foreach(var entry in result.Coverage)
        {
            if(entry.Status != CoverageStatus.Reviewed)
                entries.Add(entry);
        }

        return entries;
    }

    /// <summary>The list of a page with nothing that could not be checked.</summary>
    public static ReviewReasonsViewModel None()
    {
        return new ReviewReasonsViewModel(new List<ReasonViewModel>(), string.Empty);
    }

    [RelayCommand]
    private void ShowAll()
    {
        AllShown = true;
    }
}