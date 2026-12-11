using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Tests.Support.Screens;
using Xunit;
using static CF.App.Tests.Support.Review.UnstagedLayoutSamples;
using static CF.App.Tests.Support.Screens.LayoutPlaces;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The states of one walk through the page: where the hairline under the review bar stands in each, and the picture of each when
/// a folder is named.
/// </summary>
internal sealed class UnstagedPageWalk
{
    private readonly ViewHost _window;
    private readonly string _folder;
    private readonly string _size;
    private readonly Dictionary<string, double> _hairlines = new Dictionary<string, double>(StringComparer.Ordinal);
    private readonly Dictionary<string, Rect> _runPlaces = new Dictionary<string, Rect>(StringComparer.Ordinal);

    public UnstagedPageWalk(ViewHost window, ReviewView view, string folder, string size)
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
        AssertNothingTrimmed();

        var run = View.FindControl<BusyButton>("RunButton");

        if(run.IsEffectivelyVisible)
            _runPlaces[name] = new Rect(LeftOf(run, _window), TopOf(run, _window), run.Bounds.Width, run.Bounds.Height);

        if(_folder != null)
            _window.Save(_folder, $"{name}-{_size}.png");
    }

    /// <summary>
    /// The hairline under the bar is at one y in every state: 88 at 1500 and 130 at 760, as in the frame of round 70.
    /// </summary>
    public void AssertBarStill(double width)
    {
        var expected = width >= WideWindow ? 88 : 130;

        foreach(var name in new string[] { "pre-run", "busy-first", "blocked", "busy-bar", "empty", "staged-pre-run", "folder-chosen" })
        {
            Assert.Equal(expected, _hairlines[name], 0.5);
        }
    }

    /// <summary>
    /// The unstaged choice has one run target: the bar's run button has the same bounds in the window before the run, while each
    /// run is held, after a result and after a run that found nothing.
    /// </summary>
    public void AssertRunButtonStill()
    {
        var first = _runPlaces["pre-run"];

        foreach(var name in new string[] { "pre-run-focus", "busy-first", "run-focus", "blocked", "coverage-open", "busy-bar", "busy-scrolled", "empty" })
        {
            var place = _runPlaces[name];

            Assert.Equal(first.X, place.X, 0.5);
            Assert.Equal(first.Y, place.Y, 0.5);
            Assert.Equal(first.Width, place.Width, 0.5);
            Assert.Equal(first.Height, place.Height, 0.5);
        }
    }

    /// <summary>
    /// No text of the bar or of the head lays out with a line cut short.
    /// </summary>
    private void AssertNothingTrimmed()
    {
        var parts = new List<Visual> { View.FindControl<Border>("Bar"), View.FindControl<ScrollViewer>("ResultEmpty") };

        foreach(var verdict in _window.FindAll<StackPanel>(new VisibleControlWithName("VerdictBlock").Matches))
        {
            parts.Add(verdict);
        }

        foreach(var part in parts)
        {
            foreach(var text in DescendantsOf<TextBlock>(part))
            {
                if(!text.IsEffectivelyVisible || text.Bounds.Width <= 0)
                    continue;

                foreach(var line in text.TextLayout.TextLines)
                {
                    Assert.False(line.HasCollapsed, text.Text);
                }
            }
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