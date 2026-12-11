using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using Xunit;
using static CF.App.Tests.Support.Review.UnstagedLayoutSamples;
using static CF.App.Tests.Support.Review.UnstagedPageChecks;
using static CF.App.Tests.Support.Screens.LayoutPlaces;

namespace CF.App.Tests;

/// <summary>
/// Two things of the unstaged result at 1500 and 760 wide, dark: the whole condition of CR15-2, eleven LINQ methods, reads inside
/// its open finding, wrapped in its own tokens, while a short rule keeps its tokens of one line; and Copy all, reached with Tab from
/// the run button, draws its ring along every side as the run button does. The pictures are saved when CF_SCREENSHOTS names a folder.
/// </summary>
public sealed class UnstagedRuleAndCopyRingTests
{
    private static string ScreenshotVariable { get; } = "CF_SCREENSHOTS";

    private static string LongRuleId { get; } = "CR15-2";

    private static string ShortRuleId { get; } = "TEAM012";

    private static string LongValue { get; } = "System.Linq.Enumerable.Any<TSource>, System.Linq.Enumerable.First<TSource>, System.Linq.Enumerable.FirstOrDefault<TSource>, "
        + "System.Linq.Enumerable.Last<TSource>, System.Linq.Enumerable.LastOrDefault<TSource>, System.Linq.Enumerable.Single<TSource>, "
        + "System.Linq.Enumerable.SingleOrDefault<TSource>, System.Linq.Enumerable.Count<TSource>, System.Linq.Enumerable.LongCount<TSource>, "
        + "System.Linq.Enumerable.Min<TSource>, System.Linq.Enumerable.Max<TSource>";

    /// <summary>
    /// The open finding of CR15-2 shows its condition whole, in order, inside the finding and on the screen: "where", the property
    /// token "target", then "is one of" and the eleven methods in the joined token, which grows in lines and keeps its colour. The
    /// short condition of TEAM012 keeps its two tokens of 24 on one line.
    /// </summary>
    [AvaloniaFact]
    public async Task TheLongConditionReadsWholeInsideItsOpenFinding()
    {
        foreach(var width in new double[] { WideWindow, NarrowWindow })
        {
            using(var host = new ReviewHost(true, RepositoryRules))
            {
                var model = host.Model;
                var view = new ReviewView { DataContext = model };

                using(var window = DarkWindow(view, width))
                {
                    await ShowBlockedAsync(host, window);

                    var finding = FindingOf(model, LongRuleId);

                    finding.IsOpen = true;
                    view.FindControl<ItemsControl>("Rows").ScrollIntoView(finding);
                    window.Pump();

                    var sentence = SentenceOf(window, finding);

                    sentence.BringIntoView();
                    window.Pump();
                    window.Pump();
                    Save(window, "long-rule-open", width);

                    AssertConditionWhole(finding);
                    AssertDrawnInside(window, sentence);
                    AssertOnScreen(window, view, sentence);
                    AssertLongTokenWraps(sentence);
                    AssertShortTokensOfOneLine(window, model);
                }
            }
        }
    }

    /// <summary>
    /// Narrower than one method's name, the condition still stays inside its sentence: a name breaks inside itself.
    /// </summary>
    [AvaloniaFact]
    public async Task ANameWiderThanTheSentenceBreaksInsideItself()
    {
        using(var host = new ReviewHost(true, RepositoryRules))
        {
            var model = host.Model;
            var view = new ReviewView { DataContext = model };

            using(var window = DarkWindow(view, WideWindow))
            {
                await ShowBlockedAsync(host, window);

                var pieces = FindingOf(model, LongRuleId).Sentence;
                var narrow = new SentencePieces { Pieces = pieces, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };

                using(var small = DarkWindow(narrow, 300))
                {
                    small.Pump();

                    AssertDrawnInside(small, narrow);
                }
            }
        }
    }

    /// <summary>
    /// After a result, Tab from the run button reaches Copy all in the head: the focused button stays where it was and its line of
    /// focus runs along every side, as the run button's does, at both widths.
    /// </summary>
    [AvaloniaFact]
    public async Task CopyAllDrawsItsWholeRingAfterTabFromTheRunButton()
    {
        foreach(var width in new double[] { WideWindow, NarrowWindow })
        {
            using(var host = new ReviewHost(true, RepositoryRules))
            {
                var model = host.Model;
                var view = new ReviewView { DataContext = model };

                using(var window = DarkWindow(view, width))
                {
                    var run = view.FindControl<BusyButton>("RunButton");

                    await ShowBlockedAsync(host, window);
                    view.FocusRunButton();
                    window.Pump();

                    var focus = FocusColour(run);
                    var copy = CopyAllButton(window, model);
                    var place = PlaceOf(copy, window);

                    DrawnRing.AssertWhole(window, run, focus);
                    window.Press(PhysicalKey.Tab);
                    Save(window, "copy-all-focus", width);

                    var focused = Assert.IsAssignableFrom<Button>(FocusedElement.In(window));

                    Assert.Same(copy, focused);
                    Assert.Same(model.CopyAll, focused.FindAncestorOfType<CopyButton>().DataContext);
                    AssertRingShows(focused);
                    Assert.Equal(place, PlaceOf(focused, window));
                    DrawnRing.AssertWhole(window, focused, focus);
                }
            }
        }
    }

    private static ViewHost DarkWindow(Control content, double width)
    {
        return new ViewHost(new Window { Content = content, Width = width, Height = 900, RequestedThemeVariant = ThemeVariant.Dark });
    }

    private static async Task ShowBlockedAsync(ReviewHost host, ViewHost window)
    {
        var model = host.Model;

        model.ShowRulesLine(new RulesOn(2, 1));
        model.SelectedChoice = model.Choices[3];
        host.Review.Result = new FixedReviewResult(Blocked()).Answer;
        host.Clock.Now = LocalTime(10, 42);
        window.Pump();
        await host.RunAsync();
        window.Pump();
    }

    private static FindingViewModel FindingOf(ReviewViewModel model, string ruleId)
    {
        foreach(var item in model.Items)
        {
            if(item is FindingViewModel finding && string.CompareOrdinal(finding.RuleId, ruleId) == 0)
                return finding;
        }

        throw new InvalidOperationException("no finding of " + ruleId);
    }

    private static SentencePieces SentenceOf(ViewHost window, FindingViewModel finding)
    {
        foreach(var sentence in DescendantsOf<SentencePieces>(window.Window))
        {
            if(ReferenceEquals(sentence.DataContext, finding))
                return sentence;
        }

        throw new InvalidOperationException("the finding of " + finding.RuleId + " shows no sentence");
    }

    /// <summary>
    /// The pieces say the rule exactly: For usage, where target is one of the eleven methods in their order, forbid.
    /// </summary>
    private static void AssertConditionWhole(FindingViewModel finding)
    {
        var spoken = new List<string>();

        foreach(var piece in finding.Sentence)
        {
            spoken.Add(piece.Spoken);
        }

        Assert.Equal(new string[] { "For usage", "where target is one of " + LongValue, "forbid" }, spoken);
    }

    /// <summary>
    /// Every word drawn for the sentence lies inside the sentence, and the sentence inside the finding's body: nothing runs past the
    /// right edge where it would be cut off, and no line of text is cut short.
    /// </summary>
    private static void AssertDrawnInside(ViewHost window, SentencePieces sentence)
    {
        var edge = PlaceOf(sentence, window);
        var body = sentence.FindAncestorOfType<StackPanel>();

        if(body != null && body.Classes.Contains("findingbody"))
            Assert.True(edge.Right <= PlaceOf(body, window).Right + 0.5, "the sentence runs past the finding to " + edge.Right);

        foreach(var text in DescendantsOf<TextBlock>(sentence))
        {
            if(!text.IsEffectivelyVisible || text.Text.Length == 0)
                continue;

            var place = PlaceOf(text, window);

            Assert.True(place.X >= edge.X - 0.5 && place.Right <= edge.Right + 0.5, $"'{text.Text}' is drawn at {place.X}..{place.Right}, outside {edge.X}..{edge.Right}");
            Assert.True(text.TextLayout.WidthIncludingTrailingWhitespace <= text.Bounds.Width + 0.5, $"'{text.Text}' needs {text.TextLayout.WidthIncludingTrailingWhitespace} in {text.Bounds.Width}");
            foreach(var line in text.TextLayout.TextLines)
            {
                Assert.False(line.HasCollapsed, text.Text);
            }
        }
    }

    private static void AssertOnScreen(ViewHost window, ReviewView view, SentencePieces sentence)
    {
        var scroller = ViewHost.FirstScrollViewerIn(view.FindControl<ItemsControl>("Rows"));
        var viewport = PlaceOf(scroller, window);
        var place = PlaceOf(sentence, window);

        Assert.True(place.Y >= viewport.Y - 0.5 && place.Bottom <= viewport.Bottom + 0.5, $"the sentence is at {place.Y}..{place.Bottom}, the list shows {viewport.Y}..{viewport.Bottom}");
    }

    /// <summary>
    /// The joined token of the condition keeps the colour of a where clause and grows in lines, and the property token beside it
    /// grows with it, so the two still read as one condition.
    /// </summary>
    private static void AssertLongTokenWraps(SentencePieces sentence)
    {
        var end = TokenWith(sentence, "end");
        var start = TokenWith(sentence, "start");

        Assert.Contains("where", end.Classes);
        Assert.True(end.TryFindResource("where", end.ActualThemeVariant, out var where));
        Assert.Same(where, end.Background);
        Assert.True(end.Bounds.Height > 24, "the long token is " + end.Bounds.Height + " high");
        Assert.Equal(end.Bounds.Height, start.Bounds.Height, 0.5);
        Assert.Equal(end.Bounds.Y, start.Bounds.Y, 0.5);
    }

    /// <summary>
    /// A short condition is drawn as before: "target" and "is System.DateTime.Now" in two tokens of 24, on one line.
    /// </summary>
    private static void AssertShortTokensOfOneLine(ViewHost window, ReviewViewModel model)
    {
        var finding = FindingOf(model, ShortRuleId);

        finding.IsOpen = true;
        window.Pump();

        var sentence = SentenceOf(window, finding);
        var end = TokenWith(sentence, "end");
        var start = TokenWith(sentence, "start");

        Assert.Equal(24, end.Bounds.Height, 0.5);
        Assert.Equal(24, start.Bounds.Height, 0.5);
        Assert.Equal(PlaceOf(start, window).Y, PlaceOf(end, window).Y, 0.5);
        foreach(var token in VisibleWithClassIn(sentence, "token"))
        {
            Assert.Equal(24, token.Bounds.Height, 0.5);
        }
    }

    private static Border TokenWith(SentencePieces sentence, string side)
    {
        foreach(var token in VisibleWithClassIn(sentence, "token"))
        {
            if(token.Classes.Contains(side))
                return (Border)token;
        }

        throw new InvalidOperationException("the sentence has no token " + side);
    }

    private static Button CopyAllButton(ViewHost window, ReviewViewModel model)
    {
        foreach(var copy in DescendantsOf<CopyButton>(window.Window))
        {
            if(copy.IsEffectivelyVisible && ReferenceEquals(copy.DataContext, model.CopyAll))
                return Assert.Single(DescendantsOf<Button>(copy));
        }

        throw new InvalidOperationException("Copy all is not shown");
    }

    private static Color FocusColour(Control control)
    {
        Assert.True(control.TryFindResource("focus", control.ActualThemeVariant, out var brush));

        return ((ISolidColorBrush)brush).Color;
    }

    private static Rect PlaceOf(Control control, ViewHost window)
    {
        var at = control.TranslatePoint(new Point(0, 0), window.Window);

        Assert.True(at.HasValue);

        return new Rect(at.Value, control.Bounds.Size);
    }

    private static void Save(ViewHost window, string name, double width)
    {
        var folder = Environment.GetEnvironmentVariable(ScreenshotVariable);

        if(string.IsNullOrWhiteSpace(folder))
            return;

        window.Save(folder, $"{name}-{((int)width).ToString(CultureInfo.InvariantCulture)}.png");
    }
}