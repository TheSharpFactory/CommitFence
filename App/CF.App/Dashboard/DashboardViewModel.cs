using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CF.App.Shell;
using CF.Core.Ports;
using CF.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Dashboard;

/// <summary>The local push history and the day and rules being shown.</summary>
internal sealed partial class DashboardViewModel : ObservableObject, IScreenModel
{
    private static int FirstNever { get; } = 3;
    private static int FirstBroken { get; } = 7;

    private readonly IStatsService _stats;
    private readonly OpenedFolder _folder;
    private readonly Action<string> _openRule;
    private readonly Action _reviewNow;

    private List<DashboardRuleRow> _never = new List<DashboardRuleRow>();
    private List<DashboardRuleRow> _broken = new List<DashboardRuleRow>();

    public DashboardViewModel(IStatsService stats, OpenedFolder folder, Action<string> openRule, Action reviewNow)
    {
        _stats = stats;
        _folder = folder;
        _openRule = openRule;
        _reviewNow = reviewNow;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Day), nameof(DayLabel), nameof(DayDescription), nameof(DayCounts))]
    public partial int DayIndex { get; private set; }

    [ObservableProperty]
    public partial bool BusyRing { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMoreNever), nameof(NeverRows))]
    public partial bool AllNever { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMoreBroken), nameof(BrokenRows))]
    public partial bool AllBroken { get; private set; }

    public StatsReport Report { get; private set; }
    public bool IsLoading { get; private set; } = true;
    public bool HasReviews { get { return !IsLoading && Report != null && Report.Oldest.HasValue; } }
    public bool IsEmpty { get { return !IsLoading && (Report == null || (!Report.Oldest.HasValue && Report.ReadError == null)); } }
    public bool HasNotice { get { return !IsLoading && Notice != null; } }
    public bool CanReadAgain { get { return Report != null && Report.ReadError != null; } }
    public string Notice
    {
        get
        {
            var unreadable = Report != null ? Report.UnreadableNotice : null;

            if(Report == null || Report.ReadError == null)
                return unreadable;

            var warning = Report.ReadErrorNotice;

            return unreadable == null ? warning : warning + "\n" + unreadable;
        }
    }
    public string Period
    {
        get { return HasReviews && Report != null ? Report.Period : null; }
    }
    public IReadOnlyList<StatsDay> Days { get { return Report != null && Report.Days != null ? Report.Days : Array.Empty<StatsDay>(); } }
    public StatsDay Day { get { return Days.Count == 0 ? null : Days[DayIndex]; } }
    public string DayLabel { get { return Day != null ? Day.Label(DayIndex == Days.Count - 1) : null; } }
    public string DayDescription
    {
        get
        {
            var day = Day;

            if(day == null)
                return string.Empty;

            return day.Total == 0 ? $"{DayLabel}. No review." : $"{DayLabel}. {day.ReviewsText}: {day.CountsText()}.";
        }
    }

    public IReadOnlyList<StatsReviewCount> DayCounts { get { return Day != null ? Day.Counts() : Array.Empty<StatsReviewCount>(); } }
    public IReadOnlyList<StatsReviewCount> Counts { get; private set; } = Array.Empty<StatsReviewCount>();
    public string ChartName { get; private set; } = string.Empty;
    public string Verdict { get; private set; } = string.Empty;
    public string TimingLine { get; private set; } = string.Empty;
    public bool HasTiming { get { return TimingLine.Length != 0; } }
    public IReadOnlyList<DashboardTimeBand> Bands { get; private set; } = Array.Empty<DashboardTimeBand>();
    public string SlowestLine { get; private set; } = string.Empty;
    public bool HasSlowest { get { return SlowestLine.Length != 0; } }
    public bool HasNever { get { return _never.Count != 0; } }
    public string NeverSentence { get; private set; } = string.Empty;
    public bool HasMoreNever { get { return !AllNever && _never.Count > FirstNever; } }
    public bool HasMoreBroken { get { return !AllBroken && _broken.Count > FirstBroken; } }
    public bool HasBroken { get { return _broken.Count != 0; } }
    public string BrokenNote { get; private set; }
    public string NeverButton { get { return $"Show all {_never.Count}"; } }
    public string BrokenButton { get { return $"Show all {_broken.Count}"; } }
    public IReadOnlyList<DashboardRuleRow> NeverRows { get { return AllNever ? _never : TakeRows(_never, FirstNever); } }
    public IReadOnlyList<DashboardRuleRow> BrokenRows { get { return AllBroken ? _broken : TakeRows(_broken, FirstBroken); } }

    public static string VerdictFor(StatsDay totals)
    {
        if(totals.Total == 0)
            return totals.ReviewsText;

        var didNotPass = totals.Refused + totals.Incomplete;

        if(didNotPass == 0)
            return $"{totals.ReviewsText} allowed";

        var outcome = totals.Refused == 0 ? "incomplete" : totals.Incomplete == 0 ? "blocked" : "blocked or incomplete";

        return didNotPass == totals.Total ? $"{totals.ReviewsText} {outcome}" : $"{didNotPass} of {totals.ReviewsText} {outcome}";
    }

    public void ChooseDay(int day)
    {
        if(Days.Count > 0)
            DayIndex = Math.Clamp(day, 0, Days.Count - 1);
    }

    public void OpenRule(DashboardRuleRow row)
    {
        if(row != null && row.CanOpen)
            _openRule(row.Id);
    }

    IRelayCommand IScreenModel.AgainCommand { get { return AgainCommand; } }

    [RelayCommand]
    private async Task AgainAsync()
    {
        IsLoading = true;
        OnPropertyChanged(string.Empty);
        using(var delay = new CancellationTokenSource())
        {
            try
            {
                var read = Task.Run(ReadStats);

                if(await Task.WhenAny(read, Task.Delay(400, delay.Token)) != read)
                    BusyRing = true;

                Use(await read);
            }
            catch(GitException)
            {
                Use(null);
            }
            finally
            {
                await delay.CancelAsync();
                BusyRing = false;
                IsLoading = false;
                OnPropertyChanged(string.Empty);
            }
        }
    }

    private StatsReport ReadStats()
    {
        return _stats != null ? _stats.Read(_folder.FolderPath) : null;
    }

    [RelayCommand]
    private void ReviewNow()
    {
        _reviewNow();
    }

    [RelayCommand]
    private void ShowNever()
    {
        AllNever = true;
    }

    [RelayCommand]
    private void ShowBroken()
    {
        AllBroken = true;
    }

    private void Use(StatsReport report)
    {
        Report = report;
        ChooseDay(Days.Count - 1);
        AllNever = false;
        AllBroken = false;
        if(report == null)
            return;

        var totals = report.Totals;

        Counts = totals.Counts();
        var all = totals.Total == 0 ? totals.ReviewsText : $"{totals.ReviewsText}: {totals.CountsText()}";
        var scale = DashboardChartLayout.ScaleLabel(DashboardChartLayout.ScaleTop(Days));
        var lowerScale = char.ToLowerInvariant(scale[0]) + scale.AsSpan().Slice(1).ToString();

        ChartName = $"Reviews by day, the last 30 days, {lowerScale}. {all}. Left and Right choose a day.";
        Verdict = VerdictFor(totals);
        TimingLine = DashboardTimeBand.Summary(report.Timing);
        Bands = DashboardTimeBand.Of(report.Timing);
        SlowestLine = DashboardTimeBand.Slowest(report.Timing);
        NeverSentence = report.NeverFired.Count == 0 ? report.NeverFiredSentence.TrimEnd('.') :
            $"**{report.NeverFired.Count}** of the **{report.RulesInForce}** rules in force found nothing in 30 days";
        _never = BuildNeverRows(report.NeverFired);
        var counts = report.MostBroken;
        var maximum = counts.Count == 0 || AllEqualCounts(counts) ? 0 : counts[0].Count;

        _broken = BuildBrokenRows(counts, maximum);
        BrokenNote = counts.Count == 0 ? null : $"{counts.Count} {(counts.Count == 1 ? "rule had" : "rules had")} findings";
    }

    private static List<DashboardRuleRow> TakeRows(List<DashboardRuleRow> rows, int limit)
    {
        var count = Math.Min(limit, rows.Count);
        var taken = new List<DashboardRuleRow>(count);

        for(var i = 0; i < count; i++)
        {
            taken.Add(rows[i]);
        }

        return taken;
    }

    private static List<DashboardRuleRow> BuildNeverRows(IReadOnlyList<StatsRule> rules)
    {
        var rows = new List<DashboardRuleRow>(rules.Count);

        foreach(var rule in rules)
        {
            rows.Add(new DashboardRuleRow(rule.Id, rule, 0, 0));
        }

        return rows;
    }

    private static bool AllEqualCounts(IReadOnlyList<StatsFindingCount> counts)
    {
        var first = counts[0].Count;

        for(var i = 1; i < counts.Count; i++)
        {
            if(counts[i].Count != first)
                return false;
        }

        return true;
    }

    private static List<DashboardRuleRow> BuildBrokenRows(IReadOnlyList<StatsFindingCount> counts, long maximum)
    {
        var rows = new List<DashboardRuleRow>(counts.Count);

        foreach(var row in counts)
        {
            rows.Add(new DashboardRuleRow(row.Id, row.Rule, row.Count, maximum));
        }

        return rows;
    }
}