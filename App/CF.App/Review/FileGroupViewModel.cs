using System;
using System.Collections.Generic;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// A file with findings, as one line with its tally that folds its findings.
/// </summary>
internal sealed partial class FileGroupViewModel : ReviewListItemViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpokenName))]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFixedFindings), nameof(FixedText), nameof(SpokenCounts), nameof(SpokenName))]
    [NotifyPropertyChangedFor(nameof(BlockCount), nameof(WarnCount), nameof(HasBlock), nameof(HasWarn), nameof(BlockText), nameof(WarnText))]
    public partial int FixedCount { get; private set; }

    public FileGroupViewModel(string path, IReadOnlyList<FindingViewModel> findings, bool startsOpen)
    {
        Path = path;
        Findings = findings;
        IsOpen = startsOpen;
        RefreshFixedCount();
    }

    public string Path { get; }

    public IReadOnlyList<FindingViewModel> Findings { get; }

    /// <summary>
    /// A file new to git (untracked or intent-to-add) as a review of the unstaged changes confirmed it: its line carries "new".
    /// Always false for every other kind of review.
    /// </summary>
    public bool IsNew { get; init; }

    public void RefreshFixedCount()
    {
        FixedCount = CountFindings(IsFixed);
    }

    private int CountFindings(Func<FindingViewModel, bool> matches)
    {
        var count = 0;

        foreach(var finding in Findings)
        {
            if(matches(finding))
                count++;
        }

        return count;
    }

    private static bool IsFixed(FindingViewModel finding)
    {
        return finding.IsFixed;
    }

    private static bool ShowsBlock(FindingViewModel finding)
    {
        return finding.ShowsBlock;
    }

    private static bool ShowsWarn(FindingViewModel finding)
    {
        return finding.ShowsWarn;
    }

    public int BlockCount
    {
        get { return CountFindings(ShowsBlock); }
    }

    public int WarnCount
    {
        get { return CountFindings(ShowsWarn); }
    }

    public bool HasBlock
    {
        get
        {
            return BlockCount > 0;
        }
    }

    public bool HasWarn
    {
        get
        {
            return WarnCount > 0;
        }
    }

    public string BlockText
    {
        get
        {
            return BlockCount.ToString(CultureInfo.InvariantCulture);
        }
    }

    public string WarnText
    {
        get
        {
            return WarnCount.ToString(CultureInfo.InvariantCulture);
        }
    }

    public int Total
    {
        get
        {
            return Findings.Count;
        }
    }

    public bool HasFixedFindings
    {
        get { return FixedCount > 0; }
    }

    public string FixedText
    {
        get { return string.Create(CultureInfo.InvariantCulture, $"{FixedCount} fixed"); }
    }

    public string SpokenCounts
    {
        get
        {
            var reviewed = $"{Tally(BlockCount, "blocking")}, {Tally(WarnCount, "warning")}";

            return HasFixedFindings ? $"{reviewed}, {FixedText}" : reviewed;
        }
    }

    public string SpokenName
    {
        get
        {
            var path = IsNew ? Path + ", new" : Path;

            return $"{path}, {SpokenCounts}, {(IsOpen ? "expanded" : "folded")}";
        }
    }

    [RelayCommand]
    private void Toggle()
    {
        IsOpen = !IsOpen;
    }

    private static string Tally(int count, string word)
    {
        return $"{count} {word}";
    }
}