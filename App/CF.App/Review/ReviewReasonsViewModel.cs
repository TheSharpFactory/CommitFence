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

    /// <summary>The line above the unstaged list when it names one file and nothing else.</summary>
    public static string FileNotCheckedLine { get; } = "File not checked";

    /// <summary>The line above the unstaged list when it names files and nothing else.</summary>
    public static string FilesNotCheckedLine { get; } = "Files not checked";

    /// <summary>
    /// The line above the unstaged list when it names something that is not a file: the review's scope or a rule, alone or with
    /// files.
    /// </summary>
    public static string NotCheckedLine { get; } = "What the review could not check";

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

    /// <summary>
    /// What a review of the unstaged changes could not check, under a blocking verdict or an incomplete one; a review that warned or
    /// found nothing lists nothing, as every review does. Each file is "Could not be checked" with its reason as a sentence; what is
    /// not a file (the failure of the review's scope, a rule) keeps the tool's words. The line above names what the list holds.
    /// </summary>
    public static ReviewReasonsViewModel OfUnstaged(ReviewResult result, Action openDoctor)
    {
        if(result.Outcome != ReviewOutcome.Blocked && result.Outcome != ReviewOutcome.Incomplete)
            return None();

        var reasons = new List<ReasonViewModel>();
        var files = 0;

        foreach(var entry in result.Coverage)
        {
            if(entry.Status == CoverageStatus.Reviewed)
                continue;

            var startsOpen = reasons.Count == 0;

            if(ReviewFileRows.IsFileEntry(result, entry))
            {
                reasons.Add(ReasonViewModel.ParseChecked(entry.What, entry.Reason, startsOpen, openDoctor));
                files++;
                continue;
            }

            reasons.Add(ReasonViewModel.Parse(entry.What, entry.Reason, startsOpen, openDoctor));
        }

        if(reasons.Count == 0)
            return None();

        return new ReviewReasonsViewModel(reasons, UnstagedLine(files, reasons.Count));
    }

    private static string UnstagedLine(int files, int reasons)
    {
        if(files < reasons)
            return NotCheckedLine;

        return files == 1 ? FileNotCheckedLine : FilesNotCheckedLine;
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