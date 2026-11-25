using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using CF.App.Dashboard;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Shell;
using CF.App.Tests.Support;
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
    [Theory]
    [InlineData(11, 6, 10, 5, "+1", 9, 1)]
    [InlineData(41, 6, 10, 5, "+31", 9, 1)]
    [InlineData(27, 11, 15, 5, "+12", 9, 2)]
    [InlineData(24, 16, 20, 10, "+4", 9, 2)]
    [InlineData(39, 23, 30, 10, "+9", 9, 2)]
    [InlineData(11, 11, 15, 5, "", 9, 2)]
    public void TheChartUsesTheFourthBusiestDayAndDrawsRefusalsBeforeIncompleteAndAllowed(
        int busiest, int fourth, long top, int interval, string cap, int refused, int incomplete)
    {
        var date = new DateOnly(2026, 11, 24);
        var day = new StatsDay(date, 9, 2, busiest - 11);
        var days = new List<StatsDay> { new StatsDay(date, 0, 0, fourth), day, day, day, new StatsDay(date, 0, 0, 1) };
        Assert.Equal(top, DashboardChart.ScaleTop(days));
        Assert.Equal(interval, DashboardChart.TickInterval(top));
        Assert.Equal(cap, DashboardChart.CapLabel(day, top));
        var allowed = Math.Min(busiest, top) - refused - incomplete;
        var groups = DashboardChart.VisibleCounts(day, top).ToList();
        Assert.Collection(groups.Take(2),
            group => Assert.Equal((ReviewOutcome.Blocked, refused), (group.Kind, group.Count)),
            group => Assert.Equal((ReviewOutcome.Incomplete, incomplete), (group.Kind, group.Count)));
        Assert.Equal(allowed == 0 ? 2 : 3, groups.Count);
        if(allowed > 0)
            Assert.Equal((ReviewOutcome.Clean, allowed), (groups[2].Kind, groups[2].Count));
    }

    [Theory]
    [InlineData(12, 84, "12 of 84 reviews refused a push")]
    [InlineData(1, 1, "1 of 1 review refused a push")]
    [InlineData(1, 2, "1 of 2 reviews refused a push")]
    [InlineData(0, 2, "None of 2 reviews refused a push")]
    [InlineData(0, 1, "The one review did not refuse a push")]
    [InlineData(0, 0, "No review")]
    public void TheVerdictDescribesRefusalsForThePeriod(int refused, int total, string expected)
    {
        Assert.Equal(expected, DashboardViewModel.VerdictFor(new StatsDay(default, refused, 0, total - refused)));
    }

    [AvaloniaFact]
    public async Task TheEmptyDashboardOpensDoctor()
    {
        using var shell = new ShellHost();
        shell.Stats.Report = DashboardPictures.Month() with { Oldest = null };
        shell.Model.CurrentScreen = Screen.Dashboard;
        await shell.Model.Dashboard.AgainCommand.ExecutionTask!;
        using var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 760, Height = 1000 });
        var doctor = host.Find<Button>(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == "Open Doctor");
        Assert.NotNull(doctor);
        Assert.True(doctor.Focus(NavigationMethod.Tab));
        host.Press(PhysicalKey.Enter);
        Assert.Equal(Screen.Doctor, shell.Model.CurrentScreen);
    }

    [AvaloniaFact]
    public async Task MostBrokenShowsAnOffRuleWithItsHistoricalShare()
    {
        using var shell = new ShellHost();
        shell.Stats.Report = DashboardPictures.Month();
        shell.Model.CurrentScreen = Screen.Dashboard;
        var model = shell.Model.Dashboard;
        await model.AgainCommand.ExecutionTask!;
        var view = new DashboardView { DataContext = model };
        using var host = new ViewHost(view, 1352, 1100);

        var rule = Assert.Single(model.BrokenRows, row => row.Id == "IDE0005");
        Assert.Equal(9.0 / 31, rule.Share);
        var row = Assert.IsType<ListBoxItem>(view.BrokenList.ContainerFromIndex(3));
        var content = Assert.Single(row.GetVisualDescendants(), visual =>
            AutomationProperties.GetName(visual) == "IDE0005 Remove unnecessary usings, Off, 9 findings");
        Assert.Contains(content.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "Off");
        Assert.Contains(content.GetVisualDescendants().OfType<EffectMark>(), mark => mark.IsEffectivelyVisible && mark.Kind == EffectKind.Off);
        var bar = Assert.Single(content.GetVisualDescendants().OfType<FractionBar>(), bar => bar.IsEffectivelyVisible);
        Assert.Equal(rule.Share, bar.Fraction);

        model.ShowBrokenCommand.Execute(null);
        host.Pump();
        var removed = Assert.Single(model.BrokenRows, row => row.Id == "OLD001");
        Assert.Equal(1.0 / 31, removed.Share);
        Assert.False(removed.CanOpen);
    }

    [AvaloniaFact]
    public async Task TheChartHasOneKeyboardStopAndShowAllKeepsAllRules()
    {
        using var shell = new ShellHost();
        var report = DashboardPictures.Month();
        shell.Stats.Report = report;
        shell.Model.CurrentScreen = Screen.Dashboard;
        var model = shell.Model.Dashboard;
        await model.AgainCommand.ExecutionTask!;
        var view = new DashboardView { DataContext = model };
        using var host = new ViewHost(view, 1352, 900);
        Assert.Equal("Reviews on this machine, by the hook and on Review, 26 Oct to 24 Nov", model.Period);
        Assert.Equal("**32** of the **47** rules in force found nothing in 30 days", model.NeverSentence);
        Assert.Equal("The slowest: **48 s**, Tue 17 Nov, 09:12, 38 files", model.SlowestLine);
        Assert.Equal(new List<int> { 12, 4, 68 }, model.Counts.Select(piece => piece.Count));
        Assert.Equal("Today, 24 Nov. 3 reviews: 1 refused a push, 2 allowed.", model.DayDescription);
        Assert.Equal(3, model.NeverRows.Count);
        Assert.Equal(8, model.BrokenRows.Count);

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
        Assert.Equal(report.NeverFired.Select(rule => rule.Id), model.NeverRows.Select(row => row.Id));
        Assert.Equal(report.MostBroken.Select(rule => rule.Id), model.BrokenRows.Select(row => row.Id));
        Assert.False(model.HasMoreNever);
        Assert.False(model.HasMoreBroken);

        var rule = Assert.IsType<ListBoxItem>(view.NeverList.ContainerFromIndex(0));
        Assert.True(rule.Focus(NavigationMethod.Tab));
        host.Press(PhysicalKey.Enter);
        Assert.Equal(Screen.Rules, shell.Model.CurrentScreen);
    }

    [AvaloniaTheory]
    [InlineData(false, "each box is one review")]
    [InlineData(true, "each block is a day's reviews of one kind")]
    public async Task ChartNamesItsScaleAndProductFindingsOpenTheirScreens(bool grouped, string chartLabel)
    {
        using var shell = new ShellHost();
        var report = DashboardPictures.Month();
        var days = report.Days.Select(day => grouped ? day with { Allowed = day.Allowed + 25 } : day).ToList();
        days[^1] = days[^1] with { Allowed = 40 };
        var architecture = new StatsRule("ARCH001", "A use breaks a direction", false, Severity.Block);
        var exemption = new StatsRule("ALLOW001", "An exemption needs a reason", false, Severity.Block);
        shell.Stats.Report = report with
        {
            Days = days,
            MostBroken = [new StatsFindingCount(architecture.Id, 2, architecture), new StatsFindingCount(exemption.Id, 1, exemption)]
        };
        shell.Model.CurrentScreen = Screen.Dashboard;
        var model = shell.Model.Dashboard;
        await model.AgainCommand.ExecutionTask!;
        var view = new DashboardView { DataContext = model };
        using var host = new ViewHost(view, 1352, 900);
        Assert.Contains(chartLabel, AutomationProperties.GetName(view.Chart), StringComparison.Ordinal);
        Assert.All(model.BrokenRows, row => Assert.True(row.Blocks));
        Assert.Equal(new List<string> { architecture.Title!, exemption.Title! }, model.BrokenRows.Select(row => row.Title));

        var row = Assert.IsType<ListBoxItem>(view.BrokenList.ContainerFromIndex(0));
        Assert.True(row.Focus(NavigationMethod.Tab));
        host.Press(PhysicalKey.Enter);
        Assert.Equal(Screen.Architecture, shell.Model.CurrentScreen);

        model.OpenRule(model.BrokenRows[1]);
        Assert.Equal(Screen.Exemptions, shell.Model.CurrentScreen);
        await Signals.Until(shell.Model.Exemptions, () => shell.Model.Exemptions.ShowsList);
    }

    [AvaloniaTheory]
    [InlineData(false, 0, null)]
    [InlineData(false, 3, null)]
    [InlineData(true, 3, null)]
    [InlineData(false, 0, "Access denied")]
    [InlineData(true, 3, "Read interrupted.")]
    public async Task AnEmptyHistoryCanRunTheChangesAndReadProblemsHaveABanner(bool hasReviews, int unreadable, string? readError)
    {
        using var shell = new ShellHost();
        var report = DashboardPictures.Month();
        shell.Stats.Report = report with { Oldest = hasReviews ? report.Oldest : null, UnreadableLines = unreadable, ReadError = readError };
        shell.Model.CurrentScreen = Screen.Dashboard;
        var model = shell.Model.Dashboard;
        await model.AgainCommand.ExecutionTask!;
        using var host = new ViewHost(new DashboardView { DataContext = model }, 760, 1000);
        Assert.Equal(!hasReviews && readError == null, model.IsEmpty);
        Assert.Equal(hasReviews, model.HasReviews);
        Assert.Equal(unreadable > 0 || readError != null, model.HasNotice);
        if(unreadable > 0)
        {
            Assert.NotNull(host.Find<TextBlock>(text => text.IsEffectivelyVisible &&
                text.Text?.Contains("3 reviews in the history could not be read and are left out.", StringComparison.Ordinal) == true));
        }

        var readAgain = host.Find<Button>(button => button.IsEffectivelyVisible && Equals(button.Content, "Read again"));
        if(readError != null)
        {
            Assert.NotNull(host.Find<TextBlock>(text => text.IsEffectivelyVisible &&
                text.Text?.StartsWith($"The history of reviews could not be read: {readError.TrimEnd('.')}.{(hasReviews ? " The numbers below may leave reviews out." : string.Empty)}", StringComparison.Ordinal) == true));
            Assert.Equal(hasReviews, model.Notice!.Contains("The numbers below", StringComparison.Ordinal));
            Assert.Null(host.Find<TextBlock>(text => text.IsEffectivelyVisible && text.Text == StatsReport.EmptyHeading));

            shell.Stats.Report = report;
            Assert.NotNull(readAgain);
            Assert.True(readAgain.Focus(NavigationMethod.Tab));
            host.Press(PhysicalKey.Enter);
            await model.AgainCommand.ExecutionTask!;
            host.Pump();
            Assert.Same(report, model.Report);
            Assert.False(model.HasNotice);
            Assert.False(readAgain.IsEffectivelyVisible);
            return;
        }

        Assert.Null(readAgain);

        if(hasReviews)
            return;

        Assert.NotNull(host.Find<TextBlock>(text => text.IsEffectivelyVisible && text.Text == StatsReport.EmptyHeading));
        shell.Model.Review.SelectedChoice = shell.Model.Review.Choices[1];
        model.ReviewNowCommand.Execute(null);
        await shell.Model.Review.RunCommand.ExecutionTask!;
        Assert.Equal(Screen.Review, shell.Model.CurrentScreen);
        var scope = Assert.Single(shell.Review.Scopes);
        Assert.Equal(ScopeKind.Push, scope.Kind);
        Assert.Equal(ReviewSource.App, scope.Source);
    }
}
