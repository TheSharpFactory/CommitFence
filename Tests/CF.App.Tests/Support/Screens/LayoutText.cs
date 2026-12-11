using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using CF.App.Parts;
using Xunit;
using static CF.App.Tests.Support.Screens.LayoutPlaces;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// The text a block lays out: its words, its lines, and whether any of it is cut.
/// </summary>
internal static class LayoutText
{
    /// <summary>
    /// Whether a text block shown inside the visual has a run with these words.
    /// </summary>
    public static bool ShowsRunText(Visual within, string words)
    {
        foreach(var block in VisibleIn<TextBlock>(within))
        {
            if(string.CompareOrdinal(TextOf(block), words) == 0)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The lines a text block laid out, with the layout's markers taken out.
    /// </summary>
    public static List<string> LinesOf(TextBlock block)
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
    public static void AssertNothingCut(ViewHost window)
    {
        foreach(var text in window.FindAll<TextBlock>(IsVisible))
        {
            if(ReferenceEquals(text.Theme, text.FindResource("type-verdict")))
                AssertWhole(text);
        }

        foreach(var verdict in window.FindAll<StackPanel>(new VisibleControlWithName("VerdictBlock").Matches))
        {
            var right = RightOf(verdict, window);

            foreach(var text in DescendantsOf<TextBlock>(verdict))
            {
                if(text.IsEffectivelyVisible && text.Bounds.Width > 0)
                    Assert.True(RightOf(text, window) <= right + 0.5, text.Text);
            }
        }
    }

    public static void AssertWhole(TextBlock text)
    {
        foreach(var line in text.TextLayout.TextLines)
        {
            Assert.False(line.HasCollapsed, text.Text);
            Assert.True(line.WidthIncludingTrailingWhitespace <= text.Bounds.Width + 0.5 || line.Width <= text.Bounds.Width + 0.5, text.Text);
        }
    }
}