using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Rules.Settings;
using Xunit;
using static CF.App.Tests.Support.Review.UnstagedCoverageChecks;
using static CF.App.Tests.Support.Review.UnstagedLayoutSamples;
using static CF.App.Tests.Support.Review.UnstagedPageChecks;
using static CF.App.Tests.Support.Screens.LayoutPlaces;
using static CF.App.Tests.Support.Screens.LayoutText;

namespace CF.App.Tests;

/// <summary>
/// The layout of the unstaged review page through every state, at 1500 and 760 wide, dark, with findings shaped as the engine
/// shapes them from the repository's own rules: the bar keeps its height, the counts of a new file and of a changed one stand at
/// one place in both lists, the files not checked sit beside the other counts, code and flags are never broken, the heading fits,
/// a rerun keeps the last result under its strip, and the keyboard's rings show. The pictures are saved when CF_SCREENSHOTS names
/// a folder.
/// </summary>
public sealed class UnstagedReviewLayoutTests
{
    private static string ScreenshotVariable { get; } = "CF_SCREENSHOTS";

    /// <summary>
    /// The page from the state before a run to the folder chosen, at both widths: every state is checked on the real controls, and
    /// saved as a picture when CF_SCREENSHOTS names a folder.
    /// </summary>
    [AvaloniaFact]
    public async Task ThePageHoldsItsLayoutThroughEveryState()
    {
        var folder = Environment.GetEnvironmentVariable(ScreenshotVariable);

        foreach(var width in new double[] { WideWindow, NarrowWindow })
        {
            await WalkAsync(string.IsNullOrWhiteSpace(folder) ? null : folder, width);
        }
    }

    /// <summary>
    /// A staged review and a push review never reserve the status column, even when the result names an added path: their rows are
    /// laid out as before.
    /// </summary>
    [AvaloniaFact]
    public async Task OnlyAListWithANewFileReservesTheStatusColumn()
    {
        using(var host = new ReviewHost(true, RepositoryRules))
        {
            var model = host.Model;
            var view = new ReviewView { DataContext = model };

            using(var window = new ViewHost(view, WideWindow, 900))
            {
                host.Review.Result = new FixedReviewResult(Blocked()).Answer;
                model.SelectedChoice = model.Choices[3];
                await host.RunAsync();
                window.Pump();

                AssertReserves(model, true);

                foreach(var scope in new ScopeKind[] { ScopeKind.Staged, ScopeKind.Push })
                {
                    host.Review.Result = new FixedReviewResult(WithScope(Blocked(), scope)).Answer;
                    model.SelectedChoice = model.Choices[scope == ScopeKind.Staged ? 1 : 0];
                    await model.RefreshAsync();
                    await host.RunAsync();
                    window.Pump();

                    AssertReserves(model, false);
                    Assert.Empty(window.FindAll<Panel>(IsReservedStatusColumn));
                }
            }
        }
    }

    /// <summary>
    /// The join of the hyphens keeps a flag whole and leaves the spaces as places to break; taking the markers out gives the words back.
    /// </summary>
    [AvaloniaFact]
    public void TheHyphenJoinKeepsFlagsWholeAndSpacesBreakable()
    {
        var shown = (string)PathBreaks.Hyphens.Convert("(assume-unchanged, skip-worktree)", typeof(string), null, CultureInfo.InvariantCulture);

        Assert.Equal("(assume⁠-⁠unchanged, skip⁠-⁠worktree)", shown);
        Assert.Equal("(assume-unchanged, skip-worktree)", PathBreaks.Without(shown));
        Assert.Equal(string.Empty, PathBreaks.Hyphens.Convert(null, typeof(string), null, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// At both widths the bar's run button is the one run target of the unstaged choice: after an incomplete run, a rerun that throws
    /// and a rerun that meets a settings file it cannot use, it is where it was and the keyboard is still on it. The incomplete run
    /// failed to tell its scope and to check one file: only the file is a row of the panel and a file not checked; the scope keeps its
    /// own heading and the tool's message in the code box.
    /// </summary>
    [AvaloniaFact]
    public async Task TheRunButtonKeepsItsPlaceAndTheKeyboardAfterEveryEnd()
    {
        foreach(var width in new double[] { WideWindow, NarrowWindow })
        {
            using(var host = new ReviewHost(true, RepositoryRules))
            {
                var model = host.Model;
                var view = new ReviewView { DataContext = model };

                using(var window = new ViewHost(view, width, 900))
                {
                    var run = view.FindControl<BusyButton>("RunButton");

                    model.ShowRulesLine(new RulesOn(2, 1));
                    model.SelectedChoice = model.Choices[3];
                    window.Pump();

                    var place = PlaceOf(run, window);

                    Assert.False(view.FindControl<BusyButton>("StagedRunButton").IsEffectivelyVisible);
                    view.FocusRunButton();
                    host.Review.Result = new FixedReviewResult(IncompleteWithScope()).Answer;
                    await PressAndSettleAsync(host, window, 1);
                    Assert.True(model.Verdict.IsIncomplete);
                    Assert.Contains("main", run.Classes);
                    AssertKeptAfterTheRun(window, run);
                    AssertSamePlace(place, run, window);
                    AssertScopeIsNoFile(window, model);

                    host.Review.Failure = new InvalidOperationException("The disk went away.");
                    await PressAndSettleAsync(host, window, 2);
                    AssertKeptAfterTheRun(window, run);
                    AssertSamePlace(place, run, window);

                    host.Review.Failure = new SettingsException("The value of severity must be block or warn.", 4, 17);
                    await PressAndSettleAsync(host, window, 3);
                    host.Review.Failure = null;
                    Assert.True(model.HasBanner);
                    Assert.Same(run, FocusedElement.In(window));
                    AssertRingShows(run);
                    AssertSamePlace(place, run, window);
                }
            }
        }
    }

    /// <summary>
    /// In one pane the push and the staged changes keep their files where they were: the head's line of the other panel, and the
    /// result's list in the tail after the last finding; the head lists no result.
    /// </summary>
    [AvaloniaFact]
    public async Task TheOlderModesKeepTheirFilesInTheTail()
    {
        foreach(var scope in new ScopeKind[] { ScopeKind.Staged, ScopeKind.Push })
        {
            using(var host = new ReviewHost(true, RepositoryRules))
            {
                var model = host.Model;
                var view = new ReviewView { DataContext = model };

                using(var window = new ViewHost(view, NarrowWindow, 900))
                {
                    host.Review.Result = new FixedReviewResult(WithScope(Blocked(), scope)).Answer;
                    model.SelectedChoice = model.Choices[scope == ScopeKind.Staged ? 1 : 0];
                    await model.RefreshAsync();
                    await host.RunAsync();
                    window.Pump();

                    var rows = view.FindControl<ItemsControl>("Rows");

                    Assert.NotEmpty(window.FindAll<FilesPanel>(new VisibleControlWithClass("inline-other").Matches));
                    Assert.Empty(window.FindAll<FilesPanel>(new VisibleControlWithClass("inline-result").Matches));

                    rows.ScrollIntoView(rows.Items[rows.Items.Count - 1]);
                    window.Pump();

                    var tail = Assert.Single(window.FindAll<FilesPanel>(ShowsResultFiles));

                    Assert.Contains("inline-result", tail.Classes);
                    Assert.Equal(32, tail.Margin.Top, 0.5);
                }
            }
        }
    }

    private static async Task PressAndSettleAsync(ReviewHost host, ViewHost window, int runs)
    {
        window.Press(PhysicalKey.Enter);
        await Signals.Until(host.Model, new ReviewRunsEnded(host, runs).Holds);
        window.Pump();
    }

    private static Rect PlaceOf(Control control, ViewHost window)
    {
        return new Rect(LeftOf(control, window), TopOf(control, window), control.Bounds.Width, control.Bounds.Height);
    }

    private static void AssertSamePlace(Rect place, Control control, ViewHost window)
    {
        var now = PlaceOf(control, window);

        Assert.Equal(place.X, now.X, 0.5);
        Assert.Equal(place.Y, now.Y, 0.5);
        Assert.Equal(place.Width, now.Width, 0.5);
        Assert.Equal(place.Height, now.Height, 0.5);
    }

    /// <summary>
    /// The failed scope is no file: the panel has the one file row, the counts name one file, and the scope's reason keeps its own
    /// heading and, opened, the tool's message in the code face; the file's reason is the sentence.
    /// </summary>
    private static void AssertScopeIsNoFile(ViewHost window, ReviewViewModel model)
    {
        var file = Assert.Single(model.Panel.Files);

        Assert.Equal(Ledger, file.Path);
        Assert.Empty(window.FindAll<FileRow>(new PanelFileRow(Coverage.ReviewScope).Matches));
        Assert.DoesNotContain("2 files could not be checked", CountTexts(model.Verdict.Counts));

        var scope = ReasonAbout(model, Coverage.ReviewScope);
        var ledger = ReasonAbout(model, Ledger);

        Assert.False(scope.IsProse);
        Assert.Equal("The unstaged changes could not be read", scope.Failed);
        Assert.True(ledger.IsProse);
        Assert.Equal("Could not be checked", ledger.Failed);

        scope.IsOpen = true;
        window.Pump();

        var code = (FontFamily)window.Window.FindResource("code-font");
        var message = Assert.Single(window.FindAll<SelectableTextBlock>(new VisibleSelectableText(ScopeMessage).Matches));

        Assert.Equal(code, message.FontFamily);
        Assert.NotEmpty(window.FindAll<TextBlock>(new VisibleTextEqual("The unstaged changes could not be read").Matches));
    }

    private static ReasonViewModel ReasonAbout(ReviewViewModel model, string about)
    {
        foreach(var reason in model.Reasons.All)
        {
            if(string.CompareOrdinal(reason.About, about) == 0)
                return reason;
        }

        throw new InvalidOperationException("No reason is about " + about);
    }

    private static async Task WalkAsync(string folder, double width)
    {
        using(var host = new ReviewHost(true, RepositoryRules))
        {
            var model = host.Model;
            var view = new ReviewView { DataContext = model };
            var size = ((int)width).ToString(CultureInfo.InvariantCulture);

            using(var window = new ViewHost(new Window { Content = view, Width = width, Height = 900, RequestedThemeVariant = ThemeVariant.Dark }))
            {
                var page = new UnstagedPageWalk(window, view, folder, size);
                var run = view.FindControl<BusyButton>("RunButton");

                model.ShowRulesLine(new RulesOn(2, 1));
                model.SelectedChoice = model.Choices[3];
                window.ClearFocus();
                window.Pump();
                AssertPreRun(window, view, model);
                AssertGitAddWhole(window);
                AssertAtBarInset(window, view, StagedTile(view));
                page.At("pre-run");

                var choice = view.FindControl<SegmentedList>("Choice");
                var unstaged = choice.ContainerFromIndex(3);

                unstaged.Focus(NavigationMethod.Tab);
                window.Pump();
                AssertRingShows(unstaged);

                view.FocusRunButton();
                window.Pump();
                Assert.Same(run, FocusedElement.In(window));
                AssertRingShows(run);
                page.At("pre-run-focus");

                host.Review.Result = new FixedReviewResult(Blocked()).Answer;
                host.Clock.Now = LocalTime(10, 42);
                await FirstRunAsync(host, window, page);
                AssertKeptAfterTheRun(window, run);
                page.At("run-focus");
                AssertTabFromTheRunButton(window, model, false);

                window.ClearFocus();
                AssertBlocked(window, model, width);
                AssertCoverageWords(window);
                AssertEarlyFiles(window, model);
                AssertAtBarInset(window, view, VerdictTile(window));
                page.At("blocked");

                OpenCoverage(window, view, model, page);

                window.ClearFocus();
                AssertTabReachesTheFirstFileLine(window, model);
                AssertCountsAligned(window, model);

                host.Clock.Now = LocalTime(10, 47);
                await RerunAsync(host, window, page);
                AssertKeptAfterTheRun(window, run);

                host.Review.Result = new FixedReviewResult(Empty()).Answer;
                window.Press(PhysicalKey.Enter);
                await Signals.Until(model, new ReviewRunsSettled(host, 3).Holds);
                window.Pump();
                AssertKeptAfterTheRun(window, run);
                AssertTabFromTheRunButton(window, model, true);
                window.ClearFocus();
                AssertFlagsWhole(window);
                AssertAtBarInset(window, view, StagedTile(view));
                AssertStagedInsteadEndsAtTheRunButton(window, view);
                page.At("empty");

                model.SelectedChoice = model.Choices[1];
                await model.RefreshAsync();
                window.ClearFocus();
                window.Pump();
                AssertStagedPreRun(window, view, model);
                page.At("staged-pre-run");

                model.SelectedChoice = model.Choices[2];
                window.ClearFocus();
                page.At("folder-chosen");

                page.AssertBarStill(width);
                page.AssertRunButtonStill();
            }
        }
    }

    /// <summary>
    /// The first run, from Review now in the bar with the keyboard: while it is held the same button says "Reviewing" in the same
    /// place and keeps the keyboard, the head of the rows says "Reviewing" at the result's inset, there is no strip and no Copy all,
    /// and the chosen segment stays readable.
    /// </summary>
    private static async Task FirstRunAsync(ReviewHost host, ViewHost window, UnstagedPageWalk page)
    {
        var view = page.View;
        var run = view.FindControl<BusyButton>("RunButton");

        using(var gate = new ManualResetEventSlim())
        {
            Hold(host, gate);
            Assert.Same(run, FocusedElement.In(window));
            window.Press(PhysicalKey.Enter);
            Assert.True(host.Review.Entered.Wait(TimeSpan.FromSeconds(60)));
            window.Pump();

            Assert.True(host.Model.IsBusy);
            Assert.True(run.IsBusy);
            Assert.True(run.IsFocused);
            AssertRingShows(run);
            Assert.Equal("Reviewing, busy", AutomationProperties.GetName(run));
            Assert.False(view.FindControl<BusyButton>("StagedRunButton").IsEffectivelyVisible);
            Assert.False(view.FindControl<ScrollViewer>("ResultEmpty").IsEffectivelyVisible);
            Assert.Equal("Reviewing", Assert.Single(window.FindAll<TextBlock>(new VisibleControlWithName("Heading").Matches)).Text);
            AssertAtBarInset(window, view, VerdictTile(window));
            Assert.False(host.Model.ShowsPreviousUnstagedResult);
            Assert.Empty(window.FindAll<Border>(new VisibleControlWithName("PreviousResultStrip").Matches));
            Assert.Empty(window.FindAll<CopyButton>(IsVisible));
            AssertChosenSegmentReadable(window, view);
            page.At("busy-first");

            await ReleaseAsync(host, window, gate, 1);
        }
    }

    /// <summary>
    /// The rerun from the bar with the keyboard, while the result of 10:42 is shown: the busy button keeps the keyboard and its place,
    /// the strip stands 14 under the bar of a running review and names 10:42, the bar's cue names it too, the copy buttons are there
    /// but paused, and the results stay. Scrolled down 600, the strip and the head are gone from view and the cue still names 10:42.
    /// </summary>
    private static async Task RerunAsync(ReviewHost host, ViewHost window, UnstagedPageWalk page)
    {
        var model = host.Model;
        var view = page.View;
        var groups = new List<FileGroupViewModel>(model.FileGroups);
        var bar = view.FindControl<BusyButton>("RunButton");

        using(var gate = new ManualResetEventSlim())
        {
            Hold(host, gate);
            view.FocusRunButton();
            Assert.True(window.HasFocusWithin(bar));
            window.Press(PhysicalKey.Space);
            Assert.True(host.Review.Entered.Wait(TimeSpan.FromSeconds(60)));
            window.Pump();

            Assert.True(bar.IsBusy);
            Assert.True(window.HasFocusWithin(bar));
            Assert.Equal(groups, model.FileGroups);
            AssertStrip(window);
            AssertCue(window, view, model);
            AssertCopyingPaused(window);
            AssertNothingCut(window);
            AssertChosenSegmentReadable(window, view);
            page.At("busy-bar");

            // every finding opened, as pressing their headers does while the rerun is held, so that the page is long enough to scroll
            var scroller = ViewHost.FirstScrollViewerIn(view.FindControl<ItemsControl>("Rows"));
            var opened = OpenEveryFinding(model);

            window.Pump();
            // down 600, or to the page's end where it is shorter (at 1500 the fixture's page ends 455 down); asked twice, as the list
            // learns its true height only once the rows below are drawn
            for(var i = 0; i < 2; i++)
            {
                scroller.Offset = new Vector(0, 600);
                window.Pump();
            }

            var end = scroller.Extent.Height - scroller.Viewport.Height;

            Assert.Equal(Math.Min(600, end), scroller.Offset.Y, 0.5);
            Assert.True(scroller.Offset.Y >= 400, "the page scrolls only " + scroller.Offset.Y);
            AssertCue(window, view, model);
            AssertScrolledPastTheHead(window, scroller, model);
            page.At("busy-scrolled");

            scroller.Offset = new Vector(0, 0);
            foreach(var finding in opened)
            {
                finding.IsOpen = false;
            }

            window.Pump();
            await ReleaseAsync(host, window, gate, 2);
        }

        Assert.Empty(window.FindAll<Border>(new VisibleControlWithName("PreviousResultStrip").Matches));
        Assert.False(view.FindControl<Grid>("PreviousResultCue").IsEffectivelyVisible);
    }

    /// <summary>
    /// Opens every finding of the page that is folded, and gives back the ones it opened.
    /// </summary>
    private static List<FindingViewModel> OpenEveryFinding(ReviewViewModel model)
    {
        var opened = new List<FindingViewModel>();

        foreach(var item in model.Items)
        {
            if(item is FindingViewModel finding && !finding.IsOpen)
            {
                finding.IsOpen = true;
                opened.Add(finding);
            }
        }

        return opened;
    }

    private static void Hold(ReviewHost host, ManualResetEventSlim gate)
    {
        host.Review.Entered.Reset();
        host.Review.Gate = gate;
    }

    private static async Task ReleaseAsync(ReviewHost host, ViewHost window, ManualResetEventSlim gate, int runs)
    {
        gate.Set();
        await Signals.Until(host.Model, new ReviewRunsSettled(host, runs).Holds);
        window.Pump();
        host.Review.Gate = null;
    }

    /// <summary>
    /// The coverage of the files: in one pane, Tab from the run button to Copy all and then to the Files line's Show, and Enter; the
    /// rows show under the verdict. From 1304 wide the same keys, and the side panel already lists them. Ledger says "Not checked",
    /// Invoice "new", and the counts stand at one place.
    /// </summary>
    private static void OpenCoverage(ViewHost window, ReviewView view, ReviewViewModel model, UnstagedPageWalk page)
    {
        view.FocusRunButton();
        AssertTabFromTheRunButton(window, model, false);
        if(model.Pane.IsOnePane)
        {
            Assert.False(model.Pane.IsListed);
            window.Press(PhysicalKey.Enter);
            Assert.True(model.Pane.IsListed);
            AssertOnTheFilesShowButton(window, model);
        }

        AssertCoverageRows(window);
        AssertNothingCut(window);
        page.At("coverage-open");

        if(model.Pane.IsOnePane)
        {
            window.Press(PhysicalKey.Enter);
            Assert.False(model.Pane.IsListed);
        }
    }

    private static void AssertReserves(ReviewViewModel model, bool reserves)
    {
        Assert.NotEmpty(model.FileGroups);
        foreach(var group in model.FileGroups)
        {
            Assert.Equal(reserves, group.ReservesStatus);
            Assert.Equal(reserves ? 40 : 0, group.StatusColumnWidth);
        }

        Assert.NotEmpty(model.Panel.Files);
        foreach(var file in model.Panel.Files)
        {
            Assert.Equal(reserves, file.ReservesStatus);
            Assert.Equal(reserves ? 40 : 0, file.StatusColumnWidth);
        }
    }

    private static bool IsReservedStatusColumn(Panel panel)
    {
        return panel.IsEffectivelyVisible && panel.Width > 0 && panel.Parent is Grid && Grid.GetColumn(panel) == 1 && ContainsNewNote(panel);
    }

    private static bool ContainsNewNote(Panel panel)
    {
        foreach(var child in panel.Children)
        {
            if(child.Classes.Contains("newnote"))
                return true;
        }

        return false;
    }
}