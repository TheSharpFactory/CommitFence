using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using CF.App.Dashboard;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Dashboard;
using CF.App.Tests.Support.Screens;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Services;
using Xunit;

namespace CF.App.Tests;

/// <summary>The Dashboard presents history and uses the ordinary Review and Rules entry points.</summary>
public sealed class DashboardScreenTests
{
    /// <summary>
    /// The chart scale is set by the fourth busiest day, and a day draws its refusals before its incomplete and its allowed reviews.
    /// </summary>
    /// <param name="busiest">The number of reviews on the busiest day.</param>
    /// <param name="fourth">The number of reviews on the fourth busiest day.</param>
    /// <param name="top">The top line the scale is expected to have.</param>
    /// <param name="kindsDrawn">The number of outcome kinds the busiest day is expected to draw.</param>
    [Theory]
    [InlineData(11, 6, 10, 2)]
    [InlineData(41, 6, 10, 2)]
    [InlineData(27, 11, 15, 3)]
    [InlineData(24, 16, 20, 3)]
    [InlineData(39, 23, 30, 3)]
    [InlineData(11, 11, 15, 2)]
    public void TheChartUsesTheFourthBusiestDayAndDrawsRefusalsBeforeIncompleteAndAllowed(
        int busiest, int fourth, long top, int kindsDrawn)
    {
        var date = new DateOnly(2026, 11, 24);
        var day = new StatsDay(date, 9, 2, busiest - 11);
        var days = new List<StatsDay> { new StatsDay(date, 0, 0, fourth), day, day, day, new StatsDay(date, 0, 0, 1) };

        Assert.Equal(top, DashboardChartLayout.ScaleTop(days));

        var drawn = KindsDrawn(day, top);

        Assert.Equal(new ReviewOutcome[] { ReviewOutcome.Blocked, ReviewOutcome.Incomplete, ReviewOutcome.Clean }.Take(kindsDrawn), drawn);
    }

    /// <summary>
    /// A busy day is one box per review up to the top line, with the rest counted above it, and a busier chart groups the day into blocks.
    /// </summary>
    [Fact]
    public void ABusyDayIsOneBoxPerReviewUpToTheTopLineWithTheRestCountedAboveIt()
    {
        var date = new DateOnly(2026, 11, 24);
        var busy = new StatsDay(date, 9, 2, 30);
        var boxes = DashboardChartLayout.BoxesOf(busy, 10);
        var expectedBoxes = new List<OutcomeCount> { new OutcomeCount(ReviewOutcome.Blocked, 9), new OutcomeCount(ReviewOutcome.Incomplete, 1) };

        Assert.Equal(expectedBoxes, OutcomeCountsOf(boxes));
        Assert.Equal(276, DashboardChartLayout.ColumnHeight(busy, 10, 280), 6);
        Assert.Equal("31 more", DashboardChartLayout.TotalText(busy, 10));
        Assert.Equal("41 reviews", DashboardChartLayout.TotalText(busy, 30));
        Assert.Equal("41 reviews", busy.ReviewsText);

        var blocks = DashboardChartLayout.BlocksOf(busy, 30, 280);

        Assert.Equal(new List<double> { 58.8, 13.1, 196.1 }, RoundedHeightsOf(blocks));
        Assert.Equal(276, DashboardChartLayout.ColumnHeight(busy, 30, 280), 6);
        Assert.Equal(268, TotalHeightOf(blocks), 6);

        var lopsided = DashboardChartLayout.BlocksOf(new StatsDay(date, 1, 1, 100), 30, 240);

        AssertEveryBlockIsAtLeastFourHigh(lopsided);
        Assert.Equal(236, DashboardChartLayout.ColumnHeight(new StatsDay(date, 1, 1, 100), 30, 240), 6);

        var days = new List<StatsDay>();

        for(var i = 0; i < 30; i++)
        {
            days.Add(new StatsDay(date.AddDays(i - 29), 0, 0, 2));
        }

        days[29] = busy;
        days[28] = new StatsDay(days[28].Date, 0, 0, 25);

        var frame = new ChartFrame(1000, 30);
        var totals = DashboardChartLayout.TotalLabels(days, 10, frame, TextWidth);
        var kept = Assert.Single(totals);

        Assert.Equal(29, kept.Day);
        Assert.Equal("31 more", kept.Text);
        Assert.Equal(1000 - 49, kept.Left, 6);

        days[28] = new StatsDay(days[28].Date, 0, 0, 2);
        days[10] = new StatsDay(days[10].Date, 0, 0, 25);
        Assert.Equal(new List<int> { 10, 29 }, DaysOf(DashboardChartLayout.TotalLabels(days, 10, frame, TextWidth)));

        var narrow = new ChartFrame(400, 30);

        days[0] = new StatsDay(days[0].Date, 0, 0, 42);
        days[1] = new StatsDay(days[1].Date, 0, 0, 25);
        days[28] = new StatsDay(days[28].Date, 0, 0, 25);

        var edgeLabels = DashboardChartLayout.TotalLabels(days, 10, narrow, TextWidth);

        Assert.Equal(new List<int> { 0, 10, 29 }, DaysOf(edgeLabels));
        Assert.Equal(narrow.BoxLeft(0) + (narrow.Box / 2), edgeLabels[0].Anchor);
        Assert.Null(edgeLabels[1].Anchor);
        Assert.Equal(narrow.BoxLeft(29) + (narrow.Box / 2), edgeLabels[2].Anchor);
    }

    /// <summary>
    /// The axis keeps few lines, and small blocks never paint over each other.
    /// </summary>
    [Fact]
    public void TheAxisKeepsFewLinesAndSmallBlocksNeverPaintOverEachOther()
    {
        Assert.Equal(new List<long> { 5, 10 }, DashboardChartLayout.AxisLines(10));
        Assert.Equal(new List<long> { 10, 20 }, DashboardChartLayout.AxisLines(20));
        Assert.Equal(new List<long> { 150, 300 }, DashboardChartLayout.AxisLines(300));

        var date = new DateOnly(2026, 11, 24);
        var small = DashboardChartLayout.BlocksOf(new StatsDay(date, 1, 1, 1), 300, 240);

        Assert.Equal(new List<double> { 4.0, 4.0, 4.0 }, HeightsOf(small));
        Assert.Equal(20, DashboardChartLayout.ColumnHeight(new StatsDay(date, 1, 1, 1), 300, 240));

        var full = new StatsDay(date, 1, 1, 298);
        var blocks = DashboardChartLayout.BlocksOf(full, 300, 240);

        AssertEveryBlockIsAtLeastFourHigh(blocks);
        Assert.True(DashboardChartLayout.ColumnHeight(full, 300, 240) <= 236 + 1e-9);
    }

    /// <summary>
    /// The dates under the axis give the chosen day its place, and the line that names the chart wraps on a narrow screen.
    /// </summary>
    [AvaloniaFact]
    public void TheDatesUnderTheAxisGiveTheChosenDayItsPlaceAndTheChartsLineWraps()
    {
        var days = DashboardPictures.Month().Days;
        var wide = new ChartFrame(1000, 30);
        var narrow = new ChartFrame(400, 30);

        Assert.Equal(new List<string> { "26 Oct", "2 Nov", "9 Nov", "16 Nov", "Today" }, TextsOf(DashboardChartLayout.DateLabels(days, 29, wide, TextWidth)));
        Assert.DoesNotContain("Today", TextsOf(DashboardChartLayout.DateLabels(days, 28, wide, TextWidth)));
        Assert.Contains("23 Nov", TextsOf(DashboardChartLayout.DateLabels(days, 28, wide, TextWidth)));
        Assert.Contains("Today", TextsOf(DashboardChartLayout.DateLabels(days, 27, wide, TextWidth)));
        Assert.DoesNotContain("Today", TextsOf(DashboardChartLayout.DateLabels(days, 25, narrow, TextWidth)));
        Assert.Contains("20 Nov", TextsOf(DashboardChartLayout.DateLabels(days, 25, narrow, TextWidth)));
        Assert.Contains("Today", TextsOf(DashboardChartLayout.DateLabels(days, 22, narrow, TextWidth)));

        var sizes = new List<double>();

        foreach(var chartWidth in new double[] { 1000.0, 300.0 })
        {
            var chart = new DashboardChart { Days = days, SelectedDay = 29 };

            using(var host = new ViewHost(new StackPanel { Children = { chart } }, chartWidth, 600))
            {
                sizes.Add(chart.DesiredSize.Height);
            }
        }

        Assert.True(sizes[1] >= sizes[0] + 18);
        Assert.Equal(0, (sizes[1] - sizes[0]) % 18, 6);
    }

    /// <summary>
    /// The verdict of a period says how many reviews were blocked, incomplete or allowed.
    /// </summary>
    /// <param name="refused">The number of refused reviews.</param>
    /// <param name="incomplete">The number of incomplete reviews.</param>
    /// <param name="allowed">The number of allowed reviews.</param>
    /// <param name="expected">The sentence the verdict is expected to be.</param>
    [Theory]
    [InlineData(12, 4, 68, "16 of 84 reviews blocked or incomplete")]
    [InlineData(1, 0, 0, "1 review blocked")]
    [InlineData(1, 0, 1, "1 of 2 reviews blocked")]
    [InlineData(0, 1, 0, "1 review incomplete")]
    [InlineData(0, 1, 1, "1 of 2 reviews incomplete")]
    [InlineData(0, 0, 2, "2 reviews allowed")]
    [InlineData(0, 0, 1, "1 review allowed")]
    [InlineData(0, 0, 0, "No review")]
    public void TheVerdictDescribesReviewOutcomesForThePeriod(int refused, int incomplete, int allowed, string expected)
    {
        Assert.Equal(expected, DashboardViewModel.VerdictFor(new StatsDay(default, refused, incomplete, allowed)));
    }

    /// <summary>
    /// The empty Dashboard has a button that opens Doctor, and the keyboard presses it.
    /// </summary>
    [AvaloniaFact]
    public async Task TheEmptyDashboardOpensDoctor()
    {
        using(var shell = new ShellHost())
        {
            shell.Stats.Report = DashboardPictures.Month() with { Oldest = null };
            shell.Model.CurrentScreen = Screen.Dashboard;
            await shell.Model.Dashboard.AgainCommand.ExecutionTask;
            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 760, Height = 1000 }))
            {
                var doctor = host.Find<Button>(new VisibleControlNamed("Open Doctor").Matches);

                Assert.NotNull(doctor);
                Assert.True(doctor.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Enter);
                Assert.Equal(Screen.Doctor, shell.Model.CurrentScreen);
            }
        }
    }

    /// <summary>
    /// The most broken rules show a rule that is off with its historical share, and a rule that no longer exists cannot be opened.
    /// </summary>
    [AvaloniaFact]
    public async Task MostBrokenShowsAnOffRuleWithItsHistoricalShare()
    {
        using(var shell = new ShellHost())
        {
            shell.Stats.Report = DashboardPictures.Month();
            shell.Model.CurrentScreen = Screen.Dashboard;

            var model = shell.Model.Dashboard;

            await model.AgainCommand.ExecutionTask;

            var view = new DashboardView { DataContext = model };

            using(var host = new ViewHost(view, 1352, 1100))
            {
                var rule = SingleBrokenRow(model, "IDE0005");

                Assert.Equal(9.0 / 31, rule.Share);

                var row = Assert.IsType<ListBoxItem>(view.BrokenList.ContainerFromIndex(3));
                var content = SingleVisualNamed(row, "IDE0005 Remove unnecessary usings, Off, 9 findings");

                Assert.True(ShowsRuns(content, "Remove unnecessary usings", "\u00A0\u00A0Off"));
                Assert.True(ShowsOffMark(content));

                var bar = SingleVisibleBar(content);

                Assert.Equal(rule.Share, bar.Fraction);

                model.ShowBrokenCommand.Execute(null);
                host.Pump();

                var removed = SingleBrokenRow(model, "OLD001");

                Assert.Equal(1.0 / 31, removed.Share);
                Assert.False(removed.CanOpen);
            }
        }
    }

    /// <summary>
    /// The chart is one stop of the keyboard, and show all keeps every rule in the two lists.
    /// </summary>
    [AvaloniaFact]
    public async Task TheChartHasOneKeyboardStopAndShowAllKeepsAllRules()
    {
        using(var shell = new ShellHost())
        {
            var report = DashboardPictures.Month();

            shell.Stats.Report = report;
            shell.Model.CurrentScreen = Screen.Dashboard;

            var model = shell.Model.Dashboard;

            await model.AgainCommand.ExecutionTask;

            var view = new DashboardView { DataContext = model };

            using(var host = new ViewHost(view, 1352, 900))
            {
                Assert.Equal("Reviews of pushes on this machine, 26 Oct to 24 Nov", model.Period);
                Assert.Equal("**32** of the **47** rules in force found nothing in 30 days", model.NeverSentence);
                Assert.Equal("The slowest: **48 s**, Tue 17 Nov, 09:12, 38 files", model.SlowestLine);
                Assert.Equal(new List<int> { 12, 4, 68 }, CountsOf(model.Counts));
                Assert.Equal("Today, 24 Nov. 3 reviews: 1 blocked, 2 allowed.", model.DayDescription);
                Assert.Equal(3, model.NeverRows.Count);
                Assert.Equal(7, model.BrokenRows.Count);

                Assert.True(view.Chart.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.ArrowLeft);
                Assert.Equal("Monday 23 Nov. 4 reviews: 1 incomplete, 3 allowed.", model.DayDescription);
                Assert.True(view.Chart.KeyboardFocus);
                host.Press(PhysicalKey.Home);
                Assert.Equal(0, model.DayIndex);
                host.Press(PhysicalKey.End);
                Assert.Equal(29, model.DayIndex);

                model.ShowNeverCommand.Execute(null);
                model.ShowBrokenCommand.Execute(null);
                host.Pump();
                Assert.Equal(RuleIdsOf(report.NeverFired), RuleIdsOf(model.NeverRows));
                Assert.Equal(RuleIdsOf(report.MostBroken), RuleIdsOf(model.BrokenRows));
                Assert.False(model.HasMoreNever);
                Assert.False(model.HasMoreBroken);

                var rule = Assert.IsType<ListBoxItem>(view.NeverList.ContainerFromIndex(0));

                Assert.True(rule.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Enter);
                Assert.Equal(Screen.Rules, shell.Model.CurrentScreen);
            }
        }
    }

    /// <summary>
    /// The chart names its scale, and a finding of the product's own rules opens the screen of its rule.
    /// </summary>
    /// <param name="grouped">Whether the days are busy enough for the chart to group them into blocks.</param>
    /// <param name="chartLabel">The words of the scale that the chart's name is expected to hold.</param>
    [AvaloniaTheory]
    [InlineData(false, "each box is one review")]
    [InlineData(true, "each block is a day's reviews of one kind")]
    public async Task ChartNamesItsScaleAndProductFindingsOpenTheirScreens(bool grouped, string chartLabel)
    {
        using(var shell = new ShellHost())
        {
            var report = DashboardPictures.Month();
            var days = new List<StatsDay>();

            foreach(var day in report.Days)
            {
                days.Add(grouped ? day with { Allowed = day.Allowed + 25 } : day);
            }

            var lastIndex = days.Count - 1;

            days[lastIndex] = days[lastIndex] with { Allowed = 40 };

            var architecture = new StatsRule("ARCH001", "A use breaks a direction", false, Severity.Block);
            var exemption = new StatsRule("ALLOW001", "An exemption needs a reason", false, Severity.Block);

            shell.Stats.Report = report with
            {
                Days = days,
                MostBroken = new StatsFindingCount[] { new StatsFindingCount(architecture.Id, 2, architecture), new StatsFindingCount(exemption.Id, 1, exemption) }
            };
            shell.Model.CurrentScreen = Screen.Dashboard;

            var model = shell.Model.Dashboard;

            await model.AgainCommand.ExecutionTask;

            var view = new DashboardView { DataContext = model };

            using(var host = new ViewHost(view, 1352, 900))
            {
                Assert.Contains(chartLabel, AutomationProperties.GetName(view.Chart), StringComparison.Ordinal);

                foreach(var brokenRow in model.BrokenRows)
                {
                    Assert.True(brokenRow.Blocks);
                }

                Assert.Equal(new List<string> { architecture.Title, exemption.Title }, TitlesOf(model.BrokenRows));

                var row = Assert.IsType<ListBoxItem>(view.BrokenList.ContainerFromIndex(0));

                Assert.True(row.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Enter);
                Assert.Equal(Screen.Architecture, shell.Model.CurrentScreen);

                model.OpenRule(model.BrokenRows[1]);
                Assert.Equal(Screen.Exemptions, shell.Model.CurrentScreen);
                await Signals.Until(shell.Model.Exemptions, new ExemptionsListShown(shell.Model.Exemptions).IsMet);
            }
        }
    }

    /// <summary>
    /// An empty history can run the changes, and a history that could not be read in full or at all has a banner and a way to read it again.
    /// </summary>
    /// <param name="hasReviews">Whether the history has reviews.</param>
    /// <param name="unreadable">The number of reviews in the history that could not be read.</param>
    /// <param name="readError">The text of the error that stopped the history from being read, or null.</param>
    [AvaloniaTheory]
    [InlineData(false, 0, null)]
    [InlineData(false, 3, null)]
    [InlineData(true, 3, null)]
    [InlineData(false, 0, "Access denied")]
    [InlineData(true, 3, "Read interrupted.")]
    public async Task AnEmptyHistoryCanRunTheChangesAndReadProblemsHaveABanner(bool hasReviews, int unreadable, string readError)
    {
        using(var shell = new ShellHost())
        {
            var report = DashboardPictures.Month();

            shell.Stats.Report = report with { Oldest = hasReviews ? report.Oldest : null, UnreadableLines = unreadable, ReadError = readError };
            shell.Model.CurrentScreen = Screen.Dashboard;

            var model = shell.Model.Dashboard;

            await model.AgainCommand.ExecutionTask;
            using(var host = new ViewHost(new DashboardView { DataContext = model }, 760, 1000))
            {
                Assert.Equal(!hasReviews && readError == null, model.IsEmpty);
                Assert.Equal(hasReviews, model.HasReviews);
                Assert.Equal(unreadable > 0 || readError != null, model.HasNotice);

                if(unreadable > 0)
                    Assert.NotNull(host.Find<TextBlock>(new VisibleTextContaining("3 reviews in the history could not be read and are left out.").Matches));

                var readAgain = host.Find<Button>(new VisibleButtonWithContent("Read again").Matches);

                if(readError != null)
                {
                    var banner = hasReviews ?
                        "The history of reviews could not be read in full (read interrupted), so the numbers below may leave reviews out." :
                        "The history of reviews could not be read (access denied).";

                    Assert.NotNull(host.Find<TextBlock>(new VisibleTextStartingWith(banner).Matches));
                    Assert.Equal(hasReviews, model.Notice.Contains("so the numbers below may leave reviews out", StringComparison.Ordinal));
                    Assert.Null(host.Find<TextBlock>(new VisibleTextEqual(StatsReport.EmptyHeading).Matches));

                    shell.Stats.Report = report;
                    Assert.NotNull(readAgain);
                    Assert.True(readAgain.Focus(NavigationMethod.Tab));
                    host.Press(PhysicalKey.Enter);
                    await model.AgainCommand.ExecutionTask;
                    host.Pump();
                    Assert.Same(report, model.Report);
                    Assert.False(model.HasNotice);
                    Assert.False(readAgain.IsEffectivelyVisible);
                    return;
                }

                Assert.Null(readAgain);

                if(hasReviews)
                    return;

                Assert.NotNull(host.Find<TextBlock>(new VisibleTextEqual(StatsReport.EmptyHeading).Matches));
                shell.Model.Review.SelectedChoice = shell.Model.Review.Choices[2];
                model.ReviewNowCommand.Execute(null);
                await shell.Model.Review.RunCommand.ExecutionTask;
                Assert.Equal(Screen.Review, shell.Model.CurrentScreen);

                var scope = Assert.Single(shell.Review.Scopes);

                Assert.Equal(ScopeKind.Push, scope.Kind);
                Assert.Equal(ReviewSource.App, scope.Source);
            }
        }
    }

    private static List<ReviewOutcome> KindsDrawn(StatsDay day, long top)
    {
        var kinds = new List<ReviewOutcome>();

        if(DashboardChartLayout.UsesBlocks(top))
        {
            foreach(var block in DashboardChartLayout.BlocksOf(day, top, 280))
            {
                kinds.Add(block.Kind);
            }
        }
        else
        {
            foreach(var box in DashboardChartLayout.BoxesOf(day, top))
            {
                kinds.Add(box.Kind);
            }
        }

        return kinds;
    }

    private static List<OutcomeCount> OutcomeCountsOf(IReadOnlyList<StatsReviewCount> boxes)
    {
        var counts = new List<OutcomeCount>();

        foreach(var box in boxes)
        {
            counts.Add(new OutcomeCount(box.Kind, box.Count));
        }

        return counts;
    }

    private static List<double> HeightsOf(IReadOnlyList<ChartBlock> blocks)
    {
        var heights = new List<double>();

        foreach(var block in blocks)
        {
            heights.Add(block.Height);
        }

        return heights;
    }

    private static List<double> RoundedHeightsOf(IReadOnlyList<ChartBlock> blocks)
    {
        var heights = new List<double>();

        foreach(var block in blocks)
        {
            heights.Add(Math.Round(block.Height, 1));
        }

        return heights;
    }

    private static double TotalHeightOf(IReadOnlyList<ChartBlock> blocks)
    {
        var total = 0.0;

        foreach(var block in blocks)
        {
            total += block.Height;
        }

        return total;
    }

    private static void AssertEveryBlockIsAtLeastFourHigh(IReadOnlyList<ChartBlock> blocks)
    {
        foreach(var block in blocks)
        {
            Assert.True(block.Height >= 4);
        }
    }

    private static List<int> DaysOf(IReadOnlyList<ChartLabel> labels)
    {
        var days = new List<int>();

        foreach(var label in labels)
        {
            days.Add(label.Day);
        }

        return days;
    }

    private static double TextWidth(string text)
    {
        return text.Length * 7;
    }

    private static List<string> TextsOf(IReadOnlyList<ChartLabel> labels)
    {
        var texts = new List<string>();

        foreach(var label in labels)
        {
            texts.Add(label.Text);
        }

        return texts;
    }

    private static List<int> CountsOf(IReadOnlyList<StatsReviewCount> counts)
    {
        var numbers = new List<int>();

        foreach(var count in counts)
        {
            numbers.Add(count.Count);
        }

        return numbers;
    }

    private static List<string> RuleIdsOf(IReadOnlyList<StatsRule> rules)
    {
        var ids = new List<string>();

        foreach(var rule in rules)
        {
            ids.Add(rule.Id);
        }

        return ids;
    }

    private static List<string> RuleIdsOf(IReadOnlyList<StatsFindingCount> counts)
    {
        var ids = new List<string>();

        foreach(var count in counts)
        {
            ids.Add(count.Id);
        }

        return ids;
    }

    private static List<string> RuleIdsOf(IReadOnlyList<DashboardRuleRow> rows)
    {
        var ids = new List<string>();

        foreach(var row in rows)
        {
            ids.Add(row.Id);
        }

        return ids;
    }

    private static List<string> TitlesOf(IReadOnlyList<DashboardRuleRow> rows)
    {
        var titles = new List<string>();

        foreach(var row in rows)
        {
            titles.Add(row.Title);
        }

        return titles;
    }

    private static DashboardRuleRow SingleBrokenRow(DashboardViewModel model, string id)
    {
        var matches = new List<DashboardRuleRow>();

        foreach(var row in model.BrokenRows)
        {
            if(string.CompareOrdinal(row.Id, id) == 0)
                matches.Add(row);
        }

        return Assert.Single(matches);
    }

    private static Visual SingleVisualNamed(Visual root, string name)
    {
        var matches = new List<Visual>();

        foreach(var visual in root.GetVisualDescendants())
        {
            if(string.CompareOrdinal(AutomationProperties.GetName(visual), name) == 0)
                matches.Add(visual);
        }

        return Assert.Single(matches);
    }

    // a rule's title and its state are two runs of one text that is shown
    private static bool ShowsRuns(Visual content, string firstRun, string secondRun)
    {
        foreach(var visual in content.GetVisualDescendants())
        {
            if(visual is TextBlock text && text.IsEffectivelyVisible && text.Inlines != null && HasRun(text.Inlines, firstRun) && HasRun(text.Inlines, secondRun))
                return true;
        }

        return false;
    }

    private static bool HasRun(InlineCollection inlines, string runText)
    {
        foreach(var inline in inlines)
        {
            if(inline is Run run && string.CompareOrdinal(run.Text, runText) == 0)
                return true;
        }

        return false;
    }

    private static bool ShowsOffMark(Visual content)
    {
        foreach(var visual in content.GetVisualDescendants())
        {
            if(visual is EffectMark mark && mark.IsEffectivelyVisible && mark.Kind == EffectKind.Off)
                return true;
        }

        return false;
    }

    private static FractionBar SingleVisibleBar(Visual content)
    {
        var bars = new List<FractionBar>();

        foreach(var visual in content.GetVisualDescendants())
        {
            if(visual is FractionBar bar && bar.IsEffectivelyVisible)
                bars.Add(bar);
        }

        return Assert.Single(bars);
    }
}