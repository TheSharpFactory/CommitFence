using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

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
    private static double WideWindow { get; } = 1500;

    private static double NarrowWindow { get; } = 760;

    private static string ScreenshotVariable { get; } = "CF_SCREENSHOTS";

    private static string Invoice { get; } = "src/Billing/Invoice.cs";

    private static string Refund { get; } = "src/Billing/Refund.cs";

    private static string Ledger { get; } = "src/Billing/Ledger.cs";

    /// <summary>
    /// The exact reason the review gives a file that changed while it was read (UnstagedFileReview.ChangedWhileRead).
    /// </summary>
    private static string ChangedWhileRead { get; } = "not judged: it changed while the review read it; review again";

    private static string NothingUnstagedLead { get; } = "Git found no unstaged source changes eligible for review. Deleted files and mode-only changes have no code to check; ignored files and files Git is told to skip (assume-unchanged, skip-worktree) are not looked at.";

    /// <summary>
    /// TEAM010 and TEAM012 as the repository's commitfence.json defines them, and CR15-2 as team/commitfence.json does.
    /// </summary>
    private static string RepositoryRules { get; } = /*lang=json,strict*/ """
        {
            "rules": [
                {
                    "id": "TEAM010",
                    "language": "csharp",
                    "for": "if-statement",
                    "severity": "block",
                    "title": "No braces around a single-line if that stands alone",
                    "where": { "statementsInBody": 1, "bodyFitsOnOneLine": true, "hasElse": false, "isElseIf": false },
                    "require": { "braces": false }
                },
                {
                    "id": "TEAM012",
                    "language": "csharp",
                    "for": "usage",
                    "severity": "block",
                    "title": "Use IClock, not DateTime.Now",
                    "where": { "target": "System.DateTime.Now" },
                    "forbid": true,
                    "why": "Code that reads the clock directly cannot be given another time in a check."
                },
                {
                    "id": "CR15-2",
                    "language": "csharp",
                    "for": "usage",
                    "severity": "warn",
                    "title": "Rule 15: check this LINQ call passes no lambda; write a plain loop if it does",
                    "where": {
                        "target": [
                            "System.Linq.Enumerable.Any<TSource>", "System.Linq.Enumerable.First<TSource>", "System.Linq.Enumerable.FirstOrDefault<TSource>",
                            "System.Linq.Enumerable.Last<TSource>", "System.Linq.Enumerable.LastOrDefault<TSource>", "System.Linq.Enumerable.Single<TSource>",
                            "System.Linq.Enumerable.SingleOrDefault<TSource>", "System.Linq.Enumerable.Count<TSource>", "System.Linq.Enumerable.LongCount<TSource>",
                            "System.Linq.Enumerable.Min<TSource>", "System.Linq.Enumerable.Max<TSource>"
                        ]
                    },
                    "forbid": true,
                    "why": "These LINQ methods are written the same way with and without a lambda, so CommitFence cannot tell which one is used."
                }
            ]
        }
        """;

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

    private static async Task WalkAsync(string folder, double width)
    {
        using(var host = new ReviewHost(true, RepositoryRules))
        {
            var model = host.Model;
            var view = new ReviewView { DataContext = model };
            var size = ((int)width).ToString(CultureInfo.InvariantCulture);

            using(var window = new ViewHost(new Window { Content = view, Width = width, Height = 900, RequestedThemeVariant = ThemeVariant.Dark }))
            {
                var page = new PageWalk(window, view, folder, size);

                model.ShowRulesLine(new RulesOn(2, 1));
                model.SelectedChoice = model.Choices[3];
                window.ClearFocus();
                window.Pump();
                AssertGitAddWhole(window);
                page.At("pre-run");

                var head = view.FindControl<BusyButton>("StagedRunButton");

                head.Focus(NavigationMethod.Tab);
                window.Pump();
                AssertRingShows(head);
                page.At("pre-run-focus");

                var choice = view.FindControl<SegmentedList>("Choice");
                var unstaged = choice.ContainerFromIndex(3);

                unstaged.Focus(NavigationMethod.Tab);
                window.Pump();
                AssertRingShows(unstaged);
                page.At("choice-focus");

                host.Review.Result = new FixedReviewResult(Blocked()).Answer;
                host.Clock.Now = LocalTime(10, 42);
                await FirstRunAsync(host, window, page);
                AssertBlocked(window, model, width);
                page.At("blocked");

                AssertTabReachesTheFirstFileLine(window, model);
                page.At("blocked-focus");
                AssertCountsAligned(window, model);

                host.Clock.Now = LocalTime(10, 47);
                await RerunAsync(host, window, page);

                host.Review.Result = new FixedReviewResult(Empty()).Answer;
                await host.RunAsync();
                window.ClearFocus();
                AssertFlagsWhole(window);
                page.At("empty");

                model.SelectedChoice = model.Choices[2];
                window.ClearFocus();
                page.At("folder-chosen");

                page.AssertBarStill(width);
            }
        }
    }

    /// <summary>
    /// The first run, from Review now in the head with the keyboard: while it is held there is no strip and no Copy all.
    /// </summary>
    private static async Task FirstRunAsync(ReviewHost host, ViewHost window, PageWalk page)
    {
        var view = page.View;
        var head = view.FindControl<BusyButton>("StagedRunButton");

        using(var gate = new ManualResetEventSlim())
        {
            Hold(host, gate);
            head.Focus(NavigationMethod.Tab);
            window.Press(PhysicalKey.Enter);
            Assert.True(host.Review.Entered.Wait(TimeSpan.FromSeconds(60)));
            window.Pump();

            Assert.True(host.Model.IsBusy);
            Assert.False(host.Model.ShowsPreviousUnstagedResult);
            Assert.Empty(window.FindAll<Border>(new VisibleNamed("PreviousResultStrip").Matches));
            Assert.Empty(window.FindAll<CopyButton>(IsVisible));
            page.At("busy-head");

            await ReleaseAsync(host, window, gate, 1);
        }
    }

    /// <summary>
    /// The rerun from the bar with the keyboard, while the result of 10:42 is shown: the busy button keeps the keyboard, the strip
    /// stands 14 under the bar of a running review and names 10:42, the copy buttons are there but paused, and the results stay.
    /// </summary>
    private static async Task RerunAsync(ReviewHost host, ViewHost window, PageWalk page)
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
            AssertCopyingPaused(window);
            AssertNothingCut(window);
            page.At("busy-bar");

            await ReleaseAsync(host, window, gate, 2);
        }

        Assert.Empty(window.FindAll<Border>(new VisibleNamed("PreviousResultStrip").Matches));
    }

    private static void Hold(ReviewHost host, ManualResetEventSlim gate)
    {
        host.Review.Entered.Reset();
        host.Review.Gate = gate;
    }

    private static async Task ReleaseAsync(ReviewHost host, ViewHost window, ManualResetEventSlim gate, int runs)
    {
        gate.Set();
        await Signals.Until(host.Model, new RunsSettled(host, runs).Holds);
        window.Pump();
        host.Review.Gate = null;
    }

    /// <summary>
    /// The fixture's result: its heading, on one line at 1500 and whole at 760; its counts with the files not checked in the new
    /// style.
    /// </summary>
    private static void AssertBlocked(ViewHost window, ReviewViewModel model, double width)
    {
        Assert.Equal("2 blocking findings in unstaged changes", model.Verdict.Heading);
        Assert.Equal(new string[] { "2 blocking findings", "1 would only warn", "1 file could not be checked" }, CountTexts(model.Verdict.Counts));

        var heading = Assert.Single(window.FindAll<TextBlock>(new VisibleNamed("Heading").Matches));

        if(width >= WideWindow)
            Assert.Single(heading.TextLayout.TextLines);

        AssertNothingCut(window);
        AssertNotCheckedCount(window);
    }

    /// <summary>
    /// "1 file could not be checked" is set as the blocking count is, type-h3 in ink at the same height and on the same baseline,
    /// after the off glyph stroked in off; no warning mark is in it.
    /// </summary>
    private static void AssertNotCheckedCount(ViewHost window)
    {
        var piece = Assert.Single(window.FindAll<StackPanel>(new VisibleWithClass("notchecked").Matches));
        var words = Assert.Single(DescendantsOf<TextBlock>(piece));
        var icon = Assert.Single(DescendantsOf<Icon>(piece));
        var blocking = BlockingCountText(window);

        Assert.Equal("1 file could not be checked", words.Text);
        Assert.Same(words.FindResource("type-h3"), words.Theme);
        Assert.Same(blocking.Theme, words.Theme);
        Assert.Same(icon.FindResource("i-off"), icon.Data);
        Assert.Equal(Color.Parse("#8C8C8C"), Assert.IsType<ISolidColorBrush>(icon.Stroke, exactMatch: false).Color);
        Assert.Empty(DescendantsOf<EffectMark>(piece));
        Assert.Equal(blocking.Bounds.Height, words.Bounds.Height, 0.5);
        Assert.Equal(BaselineOf(blocking, window), BaselineOf(words, window), 0.5);
    }

    private static TextBlock BlockingCountText(ViewHost window)
    {
        foreach(var text in window.FindAll<TextBlock>(new VisibleText("2 blocking findings").Matches))
        {
            if(text.Parent is StackPanel)
                return text;
        }

        throw new InvalidOperationException("The blocking count is not on the page.");
    }

    private static double BaselineOf(TextBlock text, ViewHost window)
    {
        var at = text.TranslatePoint(new Point(0, text.TextLayout.Baseline), window.Window);

        Assert.True(at.HasValue);

        return at.Value.Y;
    }

    /// <summary>
    /// The block mark of the new Invoice and of Refund at the same x in the main list and in the panel, and the right edge of the
    /// Ledger row's "Not reviewed" at the right edge of Invoice's "new". In one pane the lines are scrolled into view and the panel
    /// is opened for the check, then the page is put back as it was.
    /// </summary>
    private static void AssertCountsAligned(ViewHost window, ReviewViewModel model)
    {
        var view = Assert.IsType<ReviewView>(window.Window.Content);
        var rows = view.FindControl<ItemsControl>("Rows");
        var invoiceMark = LineBlockMarkX(window, rows, Invoice);
        var refundMark = LineBlockMarkX(window, rows, Refund);

        Assert.Equal(invoiceMark, refundMark, 0.5);

        // in one pane the result's files are listed, once shown, after the last line, in the tail of the page
        var onePane = model.Pane.IsOnePane;

        if(onePane)
        {
            model.Pane.ToggleCommand.Execute(null);
            window.Pump();
            rows.ScrollIntoView(rows.Items[rows.Items.Count - 1]);
            window.Pump();
        }

        AssertPanelRowsAligned(window);
        if(onePane)
            model.Pane.ToggleCommand.Execute(null);

        ViewHost.FirstScrollViewerIn(rows).Offset = new Vector(0, 0);
        window.Pump();
    }

    private static void AssertPanelRowsAligned(ViewHost window)
    {
        var invoiceRow = Assert.Single(window.FindAll<FileRow>(new PanelRow(Invoice).Matches));
        var refundRow = Assert.Single(window.FindAll<FileRow>(new PanelRow(Refund).Matches));
        var ledgerRow = Assert.Single(window.FindAll<FileRow>(new PanelRow(Ledger).Matches));

        Assert.Equal(BlockMarkX(invoiceRow, "rowcounts", window), BlockMarkX(refundRow, "rowcounts", window), 0.5);

        var newNote = Assert.Single(VisibleWithClassIn(invoiceRow, "newnote"));
        var notReviewed = Assert.Single(VisibleWithClassIn(ledgerRow, "notreviewed"));

        Assert.Equal(RightOf(newNote, window), RightOf(notReviewed, window), 0.5);
    }

    /// <summary>
    /// Brings the line of a file in the main list into view, then gives the x of the block mark among its counts.
    /// </summary>
    private static double LineBlockMarkX(ViewHost window, ItemsControl rows, string path)
    {
        foreach(var item in rows.Items)
        {
            var group = item as FileGroupViewModel;

            if(group != null && string.CompareOrdinal(group.Path, path) == 0)
                rows.ScrollIntoView(group);
        }

        window.Pump();

        var line = Assert.Single(window.FindAll<Button>(new FileLine(path).Matches));

        return BlockMarkX(line, "linecounts", window);
    }

    private static double BlockMarkX(Control row, string countsClass, ViewHost window)
    {
        foreach(var counts in VisibleWithClassIn(row, countsClass))
        {
            foreach(var mark in DescendantsOf<EffectMark>(counts))
            {
                if(mark.Kind == EffectKind.Block && mark.IsEffectivelyVisible)
                    return LeftOf(mark, window);
            }
        }

        throw new InvalidOperationException("The row shows no block mark among its counts.");
    }

    /// <summary>
    /// After the run the keyboard is where the verdict put it; Tab reaches the first file line of the main list, whose ring shows.
    /// </summary>
    private static void AssertTabReachesTheFirstFileLine(ViewHost window, ReviewViewModel model)
    {
        var first = model.FileGroups[0];
        var trail = string.Empty;

        for(var i = 0; i < 40; i++)
        {
            var focused = FocusedElement.In(window) as Control;

            trail += NameOf(focused) + " > ";
            if(focused is Button && focused.Classes.Contains("fileline"))
            {
                Assert.True(ReferenceEquals(first, focused.DataContext), trail);
                AssertRingShows(focused);

                return;
            }

            window.Press(PhysicalKey.Tab);
        }

        throw new InvalidOperationException("Tab did not reach the first file line: " + trail);
    }

    private static string NameOf(Control focused)
    {
        if(focused == null)
            return "nothing";

        return focused.GetType().Name + " " + AutomationProperties.GetName(focused);
    }

    /// <summary>
    /// The strip under the bar of a running review: 14 under it, the bar 10 under what is above it, the time of the result held, one
    /// line at 1500 and whole at both widths, and said when it appears.
    /// </summary>
    private static void AssertStrip(ViewHost window)
    {
        var strip = Assert.Single(window.FindAll<Border>(new VisibleNamed("PreviousResultStrip").Matches));
        var bar = Assert.Single(window.FindAll<ProgressTrack>(new VisibleWithClass("workingbar").Matches));
        var words = Assert.Single(DescendantsOf<TextBlock>(strip));

        Assert.Contains("10:42", words.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("10:47", words.Text, StringComparison.Ordinal);
        Assert.Equal(words.Text, AutomationProperties.GetName(strip));
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(strip));
        Assert.False(strip.Focusable);
        Assert.Equal(14, TopOf(strip, window) - BottomOf(bar, window), 0.5);
        Assert.Equal(10, bar.Margin.Top, 0.5);
        AssertWhole(words);
        if(window.Window.Width >= WideWindow)
            Assert.Single(words.TextLayout.TextLines);
    }

    /// <summary>
    /// Copy all and every Copy as a prompt shown stay where they were, but cannot be pressed.
    /// </summary>
    private static void AssertCopyingPaused(ViewHost window)
    {
        var copies = window.FindAll<CopyButton>(IsVisible);

        Assert.NotEmpty(copies);
        foreach(var copy in copies)
        {
            foreach(var button in DescendantsOf<Button>(copy))
            {
                Assert.False(button.IsEffectivelyEnabled);
            }
        }
    }

    /// <summary>
    /// Before a run, the line that holds "git" holds "add"; the reader hears the plain words.
    /// </summary>
    private static void AssertGitAddWhole(ViewHost window)
    {
        var lead = Assert.Single(window.FindAll<TextBlock>(new VisibleNamedAutomation(ReviewStates.UnstagedBlankLead).Matches));
        var found = false;

        foreach(var line in LinesOf(lead))
        {
            if(line.Contains("git", StringComparison.Ordinal))
            {
                Assert.Contains("git add", line, StringComparison.Ordinal);
                found = true;
            }
        }

        Assert.True(found);
        Assert.Contains("git add", AutomationProperties.GetName(lead), StringComparison.Ordinal);
        AssertNothingCut(window);
    }

    /// <summary>
    /// After an empty run, no line ends in a hyphen: "assume-unchanged", "skip-worktree" and "mode-only" stay whole, and the reader
    /// hears them as they are spelled.
    /// </summary>
    private static void AssertFlagsWhole(ViewHost window)
    {
        var lead = Assert.Single(window.FindAll<TextBlock>(new VisibleNamedAutomation(NothingUnstagedLead).Matches));

        foreach(var line in LinesOf(lead))
        {
            Assert.False(line.TrimEnd().EndsWith('-'), line);
        }

        Assert.Contains("skip-worktree", AutomationProperties.GetName(lead), StringComparison.Ordinal);
        Assert.Contains("assume-unchanged", AutomationProperties.GetName(lead), StringComparison.Ordinal);
        AssertNothingCut(window);
    }

    /// <summary>
    /// The lines a text block laid out, with the layout's markers taken out.
    /// </summary>
    private static List<string> LinesOf(TextBlock block)
    {
        var text = TextOf(block);
        var lines = new List<string>();

        foreach(var line in block.TextLayout.TextLines)
        {
            var start = Math.Min(line.FirstTextSourceIndex, text.Length);
            var length = Math.Min(line.Length, text.Length - start);

            lines.Add(PathBreaks.Without(text.AsSpan(start, length).ToString()));
        }

        Assert.NotEmpty(lines);

        return lines;
    }

    private static string TextOf(TextBlock block)
    {
        if(block.Inlines == null || block.Inlines.Count == 0)
            return block.Text != null ? block.Text : string.Empty;

        var text = string.Empty;

        foreach(var inline in block.Inlines)
        {
            var run = inline as Run;

            if(run != null && run.Text != null)
                text += run.Text;
        }

        return text;
    }

    /// <summary>
    /// No heading of the page is trimmed or wider than its box, and nothing of the verdict reaches past its column.
    /// </summary>
    private static void AssertNothingCut(ViewHost window)
    {
        foreach(var text in window.FindAll<TextBlock>(IsVisible))
        {
            if(ReferenceEquals(text.Theme, text.FindResource("type-verdict")))
                AssertWhole(text);
        }

        foreach(var verdict in window.FindAll<StackPanel>(new VisibleNamed("VerdictBlock").Matches))
        {
            var right = RightOf(verdict, window);

            foreach(var text in DescendantsOf<TextBlock>(verdict))
            {
                if(text.IsEffectivelyVisible && text.Bounds.Width > 0)
                    Assert.True(RightOf(text, window) <= right + 0.5, text.Text);
            }
        }
    }

    private static void AssertWhole(TextBlock text)
    {
        foreach(var line in text.TextLayout.TextLines)
        {
            Assert.False(line.HasCollapsed, text.Text);
            Assert.True(line.WidthIncludingTrailingWhitespace <= text.Bounds.Width + 0.5 || line.Width <= text.Bounds.Width + 0.5, text.Text);
        }
    }

    /// <summary>
    /// A ring of the keyboard drawn over the control: the part of its template named Ring is shown.
    /// </summary>
    private static void AssertRingShows(Control control)
    {
        foreach(var part in control.GetVisualDescendants())
        {
            var named = part as Control;

            if(named != null && string.CompareOrdinal(named.Name, "Ring") == 0)
            {
                Assert.True(named.IsVisible);
                Assert.True(control.IsFocused);

                return;
            }
        }

        throw new InvalidOperationException("The control has no ring.");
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

    private static List<string> CountTexts(IReadOnlyList<CountPieceViewModel> counts)
    {
        var texts = new List<string>();

        foreach(var count in counts)
        {
            texts.Add(count.Text);
        }

        return texts;
    }

    private static List<T> DescendantsOf<T>(Visual within)
        where T : Visual
    {
        var found = new List<T>();

        foreach(var descendant in within.GetVisualDescendants())
        {
            var match = descendant as T;

            if(match != null && match.IsVisible)
                found.Add(match);
        }

        return found;
    }

    private static List<Control> VisibleWithClassIn(Visual within, string name)
    {
        var found = new List<Control>();

        foreach(var descendant in within.GetVisualDescendants())
        {
            var control = descendant as Control;

            if(control != null && control.IsEffectivelyVisible && control.Classes.Contains(name))
                found.Add(control);
        }

        return found;
    }

    private static bool IsVisible(Control control)
    {
        return control.IsEffectivelyVisible;
    }

    private static double LeftOf(Visual visual, ViewHost window)
    {
        var at = visual.TranslatePoint(new Point(0, 0), window.Window);

        Assert.True(at.HasValue);

        return at.Value.X;
    }

    private static double RightOf(Visual visual, ViewHost window)
    {
        return LeftOf(visual, window) + visual.Bounds.Width;
    }

    private static double TopOf(Visual visual, ViewHost window)
    {
        var at = visual.TranslatePoint(new Point(0, 0), window.Window);

        Assert.True(at.HasValue);

        return at.Value.Y;
    }

    private static double BottomOf(Visual visual, ViewHost window)
    {
        return TopOf(visual, window) + visual.Bounds.Height;
    }

    /// <summary>
    /// A moment of the day of the fixture by the clock of this machine, so the page shows it as written.
    /// </summary>
    private static DateTimeOffset LocalTime(int hour, int minute)
    {
        var local = new DateTime(2026, 12, 10, hour, minute, 0, DateTimeKind.Unspecified);

        return new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    }

    /// <summary>
    /// The fixture: Invoice new to git with TEAM010 at line 88, Refund with TEAM012 at line 41 and CR15-2 at line 57, and Ledger not
    /// judged because it changed while it was read. Each message is its rule's title, as the engine makes it for a rule with none.
    /// </summary>
    private static ReviewResult Blocked()
    {
        var findings = new List<Finding>
        {
            Samples.Finding(new FindingSample { File = Invoice, Line = 88, RuleId = "TEAM010", Severity = Severity.Block, Message = "No braces around a single-line if that stands alone" }),
            Samples.Finding(new FindingSample { File = Refund, Line = 41, RuleId = "TEAM012", Severity = Severity.Block, Message = "Use IClock, not DateTime.Now" }),
            Samples.Finding(new FindingSample { File = Refund, Line = 57, RuleId = "CR15-2", Severity = Severity.Warn, Message = "Rule 15: check this LINQ call passes no lambda; write a plain loop if it does" })
        };
        var coverage = new List<Coverage> { Samples.Reviewed(Invoice), Samples.Reviewed(Refund), Samples.NotReviewed(Ledger, ChangedWhileRead) };
        var added = new HashSet<string>(StringComparer.Ordinal) { Invoice };

        return Unstaged(ReviewOutcome.Blocked, findings, coverage, added);
    }

    private static ReviewResult Empty()
    {
        return Unstaged(ReviewOutcome.Clean, new List<Finding>(), new List<Coverage>(), new HashSet<string>(StringComparer.Ordinal));
    }

    private static ReviewResult Unstaged(ReviewOutcome outcome, List<Finding> findings, List<Coverage> coverage, HashSet<string> added)
    {
        return new ReviewResult
        {
            Outcome = outcome,
            Findings = findings,
            Coverage = coverage,
            Skipped = new List<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.FromSeconds(0.8),
            Scope = ScopeKind.Unstaged,
            AddedPaths = added.ToFrozenSet(StringComparer.Ordinal)
        };
    }

    private static ReviewResult WithScope(ReviewResult result, ScopeKind scope)
    {
        return new ReviewResult
        {
            Outcome = result.Outcome,
            Findings = result.Findings,
            Coverage = result.Coverage,
            Skipped = result.Skipped,
            Summary = result.Summary,
            Duration = result.Duration,
            Scope = scope,
            AddedPaths = result.AddedPaths
        };
    }

    /// <summary>
    /// The states of one walk through the page: where the hairline under the review bar stands in each, and the picture of each when
    /// a folder is named.
    /// </summary>
    private sealed class PageWalk
    {
        private readonly ViewHost _window;
        private readonly string _folder;
        private readonly string _size;
        private readonly Dictionary<string, double> _hairlines = new Dictionary<string, double>(StringComparer.Ordinal);

        public PageWalk(ViewHost window, ReviewView view, string folder, string size)
        {
            _window = window;
            View = view;
            _folder = folder;
            _size = size;
        }

        public ReviewView View { get; }

        public void At(string name)
        {
            _window.Pump();
            _hairlines[name] = Hairline();
            if(_folder != null)
                _window.Save(_folder, $"{name}-{_size}.png");
        }

        /// <summary>
        /// The hairline under the bar is at one y in every state: 88 at 1500 and 130 at 760, as in the frame of round 70.
        /// </summary>
        public void AssertBarStill(double width)
        {
            var expected = width >= WideWindow ? 88 : 130;

            foreach(var name in new string[] { "pre-run", "busy-head", "blocked", "busy-bar", "empty", "folder-chosen" })
            {
                Assert.Equal(expected, _hairlines[name], 0.5);
            }
        }

        private double Hairline()
        {
            var bar = (Border)View.FindControl<Border>("Bar").Parent;
            var at = bar.TranslatePoint(new Point(0, bar.Bounds.Height - 1), View);

            Assert.True(at.HasValue);

            return at.Value.Y;
        }
    }

    /// <summary>
    /// The review was asked so many times and its result is shown.
    /// </summary>
    private sealed class RunsSettled
    {
        private readonly ReviewHost _host;
        private readonly int _runs;

        public RunsSettled(ReviewHost host, int runs)
        {
            _host = host;
            _runs = runs;
        }

        public bool Holds()
        {
            return _host.Review.Scopes.Count == _runs && !_host.Model.IsBusy && _host.Model.HasResult;
        }
    }

    private sealed class VisibleNamed
    {
        private readonly string _name;

        public VisibleNamed(string name)
        {
            _name = name;
        }

        public bool Matches(Control control)
        {
            return control.IsEffectivelyVisible && string.CompareOrdinal(control.Name, _name) == 0;
        }
    }

    private sealed class VisibleNamedAutomation
    {
        private readonly string _name;

        public VisibleNamedAutomation(string name)
        {
            _name = name;
        }

        public bool Matches(Control control)
        {
            return control.IsEffectivelyVisible && string.CompareOrdinal(AutomationProperties.GetName(control), _name) == 0;
        }
    }

    private sealed class VisibleWithClass
    {
        private readonly string _name;

        public VisibleWithClass(string name)
        {
            _name = name;
        }

        public bool Matches(Control control)
        {
            return control.IsEffectivelyVisible && control.Classes.Contains(_name);
        }
    }

    private sealed class VisibleText
    {
        private readonly string _text;

        public VisibleText(string text)
        {
            _text = text;
        }

        public bool Matches(TextBlock block)
        {
            return block.IsEffectivelyVisible && string.Equals(block.Text, _text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The line of a file in the main list.
    /// </summary>
    private sealed class FileLine
    {
        private readonly string _path;

        public FileLine(string path)
        {
            _path = path;
        }

        public bool Matches(Button button)
        {
            var group = button.DataContext as FileGroupViewModel;

            return button.IsEffectivelyVisible && button.Classes.Contains("fileline") && group != null && string.CompareOrdinal(group.Path, _path) == 0;
        }
    }

    /// <summary>
    /// The row of a file in the Files panel.
    /// </summary>
    private sealed class PanelRow
    {
        private readonly string _path;

        public PanelRow(string path)
        {
            _path = path;
        }

        public bool Matches(FileRow row)
        {
            var file = row.DataContext as PanelFileViewModel;

            return row.IsEffectivelyVisible && file != null && string.CompareOrdinal(file.Path, _path) == 0;
        }
    }
}