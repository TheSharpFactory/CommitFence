using System;
using System.Collections.Generic;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Tests.Support.Screens;
using Xunit;
using static CF.App.Tests.Support.Review.UnstagedLayoutSamples;
using static CF.App.Tests.Support.Screens.DrawnContrast;
using static CF.App.Tests.Support.Screens.LayoutPlaces;
using static CF.App.Tests.Support.Screens.LayoutText;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// What the unstaged review page shows in each state of a run: the bar, the head, the keyboard, the strip and the cue.
/// </summary>
internal static class UnstagedPageChecks
{
    /// <summary>
    /// Nothing moved the keyboard when the run ended: the run button that was pressed still has it, with its ring, and is now named
    /// "Review again".
    /// </summary>
    public static void AssertKeptAfterTheRun(ViewHost window, BusyButton run)
    {
        Assert.True(run.IsEffectivelyVisible);
        Assert.False(run.IsBusy);
        Assert.Same(run, FocusedElement.In(window));
        AssertRingShows(run);
        Assert.Equal("Review again", AutomationProperties.GetName(run));
    }

    /// <summary>
    /// From the run button, Tab goes to the first stop of the head: Copy all after a result (then, in one pane, the Files line's Show),
    /// and "Review staged changes instead" after a run that found nothing.
    /// </summary>
    public static void AssertTabFromTheRunButton(ViewHost window, ReviewViewModel model, bool empty)
    {
        window.Press(PhysicalKey.Tab);

        var focused = Assert.IsAssignableFrom<Control>(FocusedElement.In(window));

        if(empty)
        {
            Assert.Equal("StagedInsteadButton", focused.Name);
            return;
        }

        var copy = focused.FindAncestorOfType<CopyButton>();

        Assert.NotNull(copy);
        Assert.Same(model.CopyAll, copy.DataContext);

        if(!model.Pane.IsOnePane)
            return;

        window.Press(PhysicalKey.Tab);
        AssertOnTheFilesShowButton(window, model);
    }

    public static void AssertOnTheFilesShowButton(ViewHost window, ReviewViewModel model)
    {
        var focused = Assert.IsAssignableFrom<Button>(FocusedElement.In(window));
        var panel = focused.FindAncestorOfType<FilesPanel>();

        Assert.NotNull(panel);
        Assert.Contains("inline-result", panel.Classes);
        Assert.Equal(model.Pane.ToggleName, AutomationProperties.GetName(focused));
        AssertRingShows(focused);
    }

    /// <summary>
    /// Before a run: the title names the scope, the facts row says what is read and how many rules are on, neutrally, the lead opens
    /// with "Not reviewed yet.", the head holds no button, and the one run button is the bar's, filled, "Review now".
    /// </summary>
    public static void AssertPreRun(ViewHost window, ReviewView view, ReviewViewModel model)
    {
        var run = view.FindControl<BusyButton>("RunButton");

        Assert.Equal("Unstaged changes", view.FindControl<TextBlock>("StagedTitle").Text);
        Assert.True(view.FindControl<TextBlock>("StagedTitle").IsEffectivelyVisible);
        Assert.Equal("On disk, against the staged copy", Assert.Single(model.Verdict.Facts).Text);
        Assert.True(Assert.Single(model.Verdict.Facts).IsUnstaged);
        Assert.True(ShowsRunText(view.FindControl<ScrollViewer>("ResultEmpty"), "On disk, against the staged copy"));
        Assert.True(view.FindControl<TextBlock>("NeutralRules").IsEffectivelyVisible);
        Assert.StartsWith("Not reviewed yet.", model.Verdict.Lead, StringComparison.Ordinal);
        Assert.Empty(VisibleIn<Button>(view.FindControl<StackPanel>("StagedActions")));
        Assert.False(view.FindControl<BusyButton>("StagedRunButton").IsEffectivelyVisible);
        Assert.True(run.IsEffectivelyVisible);
        Assert.Contains("main", run.Classes);
        Assert.Equal("Review now", AutomationProperties.GetName(run));
    }

    /// <summary>
    /// The staged changes before a review are as they were: Review now in their head, which is the run button the keyboard is put on,
    /// and the tile 32 from the side in one pane.
    /// </summary>
    public static void AssertStagedPreRun(ViewHost window, ReviewView view, ReviewViewModel model)
    {
        var head = view.FindControl<BusyButton>("StagedRunButton");

        Assert.Equal(VerdictKind.StagedReady, model.Verdict.Kind);
        Assert.True(head.IsEffectivelyVisible);
        Assert.False(view.FindControl<BusyButton>("RunButton").IsEffectivelyVisible);
        Assert.Equal(model.Pane.IsOnePane ? 32 : 104, LeftOf(StagedTile(view), window), 0.5);

        view.FocusRunButton();
        window.Pump();
        Assert.Same(head, FocusedElement.In(window));
        window.ClearFocus();
    }

    /// <summary>
    /// The tile of the head stands at the bar's inset: where the bar's "Review" starts, 24 in one pane and 104 at 1500.
    /// </summary>
    public static void AssertAtBarInset(ViewHost window, ReviewView view, Control tile)
    {
        var word = view.FindControl<Grid>("BarGrid").Children[0];

        Assert.Equal(LeftOf(word, window), LeftOf(tile, window), 0.5);
        Assert.Equal(window.Window.Width >= WideWindow ? 104 : 24, LeftOf(tile, window), 0.5);
    }

    /// <summary>
    /// In one pane, after a run that found nothing, the last action of the head ends where the run button ends.
    /// </summary>
    public static void AssertStagedInsteadEndsAtTheRunButton(ViewHost window, ReviewView view)
    {
        var instead = view.FindControl<Button>("StagedInsteadButton");

        Assert.True(instead.IsEffectivelyVisible);
        if(window.Window.Width < WideWindow)
            Assert.Equal(RightOf(view.FindControl<BusyButton>("RunButton"), window), RightOf(instead, window), 0.5);
    }

    public static Control StagedTile(ReviewView view)
    {
        return view.FindControl<Grid>("StagedHead").Children[0];
    }

    /// <summary>
    /// The tile of the verdict in the head of the rows.
    /// </summary>
    public static Control VerdictTile(ViewHost window)
    {
        var verdict = Assert.Single(window.FindAll<StackPanel>(new VisibleControlWithName("VerdictBlock").Matches));

        foreach(var border in VisibleWithClassIn(verdict, "badge"))
        {
            return border;
        }

        throw new InvalidOperationException("The verdict shows no tile.");
    }

    /// <summary>
    /// While a review runs the choice is disabled, and the chosen segment keeps its words in ink: its brightest pixels are at least
    /// 4.5:1 against its thumb in the frame drawn.
    /// </summary>
    public static void AssertChosenSegmentReadable(ViewHost window, ReviewView view)
    {
        var choice = view.FindControl<SegmentedList>("Choice");
        var chosen = Assert.IsAssignableFrom<Control>(choice.ContainerFromIndex(3));
        var words = Assert.Single(VisibleWithClassIn(chosen, "segment"));
        var thumb = Assert.IsAssignableFrom<Border>(FindNamed(chosen, "Thumb"));
        var thumbColor = Assert.IsType<ISolidColorBrush>(thumb.Background, exactMatch: false).Color;

        Assert.False(chosen.IsEffectivelyEnabled);
        Assert.Equal(Color.Parse("#EDEDED"), Assert.IsType<ISolidColorBrush>(((TextBlock)words).Foreground, exactMatch: false).Color);
        Assert.Equal(Color.Parse("#555555"), thumbColor);
        Assert.True(HighestContrast(window, words, thumbColor) >= 4.5);
    }

    /// <summary>
    /// The cue in the bar while a rerun holds the last result: inside the bar, 12 left of the run button, the held time in its words
    /// and the whole sentence in its name and tooltip; it takes no tab stop and is not announced.
    /// </summary>
    public static void AssertCue(ViewHost window, ReviewView view, ReviewViewModel model)
    {
        var cue = view.FindControl<Grid>("PreviousResultCue");
        var bar = view.FindControl<Border>("Bar");
        var run = view.FindControl<BusyButton>("RunButton");
        var words = Assert.Single(DescendantsOf<TextBlock>(cue));

        Assert.True(cue.IsEffectivelyVisible);
        Assert.True(LeftOf(cue, window) >= LeftOf(bar, window) - 0.5);
        Assert.True(TopOf(cue, window) >= TopOf(bar, window) - 0.5);
        Assert.True(BottomOf(cue, window) <= BottomOf(bar, window) + 0.5);
        Assert.Equal(LeftOf(run, window) - 12, RightOf(cue, window), 0.5);
        Assert.Equal(model.PreviousUnstagedResultCue, words.Text);
        Assert.Equal("Showing the review from 10:42", words.Text);
        Assert.Equal(model.PreviousUnstagedResultText, AutomationProperties.GetName(cue));
        Assert.Equal(model.PreviousUnstagedResultText, ToolTip.GetTip(cue));
        Assert.Equal(AutomationLiveSetting.Off, AutomationProperties.GetLiveSetting(cue));
        Assert.False(cue.Focusable);
        AssertWhole(words);
        Assert.Single(words.TextLayout.TextLines);
    }

    /// <summary>
    /// Scrolled down: the head, with its strip, is above the rows' view, and a finding's Copy as a prompt is in view and paused.
    /// </summary>
    public static void AssertScrolledPastTheHead(ViewHost window, ScrollViewer scroller, ReviewViewModel model)
    {
        var top = TopOf(scroller, window);
        var bottom = BottomOf(scroller, window);

        foreach(var strip in window.FindAll<Border>(new VisibleControlWithName("PreviousResultStrip").Matches))
        {
            Assert.True(BottomOf(strip, window) <= top + 0.5);
        }

        foreach(var verdict in window.FindAll<StackPanel>(new VisibleControlWithName("VerdictBlock").Matches))
        {
            Assert.True(BottomOf(verdict, window) <= top + 0.5);
        }

        var paused = 0;

        foreach(var copy in window.FindAll<CopyButton>(IsVisible))
        {
            if(ReferenceEquals(copy.DataContext, model.CopyAll) || TopOf(copy, window) < top || BottomOf(copy, window) > bottom)
                continue;

            foreach(var button in DescendantsOf<Button>(copy))
            {
                Assert.False(button.IsEffectivelyEnabled);
                paused++;
            }
        }

        Assert.True(paused > 0);
    }

    /// <summary>
    /// The fixture's result: its heading, on one line at 1500 and whole at 760; its counts with the files not checked in the new
    /// style.
    /// </summary>
    public static void AssertBlocked(ViewHost window, ReviewViewModel model, double width)
    {
        Assert.Equal("2 blocking findings in unstaged changes", model.Verdict.Heading);
        Assert.Equal(new string[] { "2 blocking findings", "1 would only warn", "1 file could not be checked" }, CountTexts(model.Verdict.Counts));

        var heading = Assert.Single(window.FindAll<TextBlock>(new VisibleControlWithName("Heading").Matches));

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
        var piece = Assert.Single(window.FindAll<StackPanel>(new VisibleControlWithClass("notchecked").Matches));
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
        foreach(var text in window.FindAll<TextBlock>(new VisibleTextEqual("2 blocking findings").Matches))
        {
            if(text.Parent is StackPanel)
                return text;
        }

        throw new InvalidOperationException("The blocking count is not on the page.");
    }

    /// <summary>
    /// After the run the keyboard is where the verdict put it; Tab reaches the first file line of the main list, whose ring shows.
    /// </summary>
    public static void AssertTabReachesTheFirstFileLine(ViewHost window, ReviewViewModel model)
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
    public static void AssertStrip(ViewHost window)
    {
        var strip = Assert.Single(window.FindAll<Border>(new VisibleControlWithName("PreviousResultStrip").Matches));
        var bar = Assert.Single(window.FindAll<ProgressTrack>(new VisibleControlWithClass("workingbar").Matches));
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
    public static void AssertCopyingPaused(ViewHost window)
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
    public static void AssertGitAddWhole(ViewHost window)
    {
        var lead = Assert.Single(window.FindAll<TextBlock>(new VisibleControlNamed(ReviewStates.UnstagedBlankLead).Matches));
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
    public static void AssertFlagsWhole(ViewHost window)
    {
        var lead = Assert.Single(window.FindAll<TextBlock>(new VisibleControlNamed(NothingUnstagedLead).Matches));

        foreach(var line in LinesOf(lead))
        {
            Assert.False(line.TrimEnd().EndsWith('-'), line);
        }

        Assert.Contains("skip-worktree", AutomationProperties.GetName(lead), StringComparison.Ordinal);
        Assert.Contains("assume-unchanged", AutomationProperties.GetName(lead), StringComparison.Ordinal);
        AssertNothingCut(window);
    }

    /// <summary>
    /// A ring of the keyboard drawn over the control: the part of its template named Ring is shown.
    /// </summary>
    public static void AssertRingShows(Control control)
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

    public static List<string> CountTexts(IReadOnlyList<CountPieceViewModel> counts)
    {
        var texts = new List<string>();

        foreach(var count in counts)
        {
            texts.Add(count.Text);
        }

        return texts;
    }
}