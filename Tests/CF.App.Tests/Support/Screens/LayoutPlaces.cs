using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Xunit;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// Where a control is drawn in the window, and the controls shown inside another.
/// </summary>
internal static class LayoutPlaces
{
    public static Control FindNamed(Visual within, string name)
    {
        foreach(var descendant in within.GetVisualDescendants())
        {
            var control = descendant as Control;

            if(control != null && string.CompareOrdinal(control.Name, name) == 0)
                return control;
        }

        return null;
    }

    public static List<T> VisibleIn<T>(Visual within)
        where T : Control
    {
        var found = new List<T>();

        foreach(var descendant in within.GetVisualDescendants())
        {
            var match = descendant as T;

            if(match != null && match.IsEffectivelyVisible)
                found.Add(match);
        }

        return found;
    }

    public static double BaselineOf(TextBlock text, ViewHost window)
    {
        var at = text.TranslatePoint(new Point(0, text.TextLayout.Baseline), window.Window);

        Assert.True(at.HasValue);

        return at.Value.Y;
    }

    public static List<T> DescendantsOf<T>(Visual within)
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

    public static List<Control> VisibleWithClassIn(Visual within, string name)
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

    public static bool IsVisible(Control control)
    {
        return control.IsEffectivelyVisible;
    }

    public static double LeftOf(Visual visual, ViewHost window)
    {
        var at = visual.TranslatePoint(new Point(0, 0), window.Window);

        Assert.True(at.HasValue);

        return at.Value.X;
    }

    public static double RightOf(Visual visual, ViewHost window)
    {
        return LeftOf(visual, window) + visual.Bounds.Width;
    }

    public static double TopOf(Visual visual, ViewHost window)
    {
        var at = visual.TranslatePoint(new Point(0, 0), window.Window);

        Assert.True(at.HasValue);

        return at.Value.Y;
    }

    public static double BottomOf(Visual visual, ViewHost window)
    {
        return TopOf(visual, window) + visual.Bounds.Height;
    }
}