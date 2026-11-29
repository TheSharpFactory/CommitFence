using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Collections;
using CF.Core.Services;

namespace CF.App.Dashboard;

/// <summary>What the thirty-day chart draws and where, apart from drawing it.</summary>
internal static class DashboardChartLayout
{
    public static double LabelsHeight { get; } = 28;
    public static double CaptionLine { get; } = 18;
    public static string CaptionTail { get; } = ". Click a day, or use Left and Right, for its numbers.";

    private static double Gap { get; } = 4;
    private static double Closest { get; } = 8;
    private static double LeastBlock { get; } = 4;
    private static long MostBoxes { get; } = 20;
    private static long MostFullSteps { get; } = 15;
    private static string BoxesCaption { get; } = "Each box is one review";
    private static string BlocksCaption { get; } = "Each block is a day's reviews of one kind";

    /// <summary>How high the scale is: more when the screen has two columns.</summary>
    public static double ScaleHeight(bool twoColumns)
    {
        return twoColumns ? 280 : 240;
    }

    /// <summary>The top line: the fourth busiest day rounded up to 5 (to 10 above 15), at least 10.</summary>
    public static long ScaleTop(IReadOnlyList<StatsDay> days)
    {
        var fourth = FourthHighestTotal(days);
        var interval = fourth <= MostFullSteps ? 5L : 10L;

        return Math.Max(10, ((fourth + interval - 1) / interval) * interval);
    }

    /// <summary>The gridlines above the baseline: every step up to a top of 20, then only the middle and the top.</summary>
    public static IReadOnlyList<long> AxisLines(long top)
    {
        if(top > MostBoxes)
            return new long[] { top / 2, top };

        var interval = top <= MostFullSteps ? 5L : 10L;
        var count = (int)(top / interval);
        var lines = new List<long>(count);

        for(var i = 0; i < count; i++)
        {
            lines.Add((i + 1) * interval);
        }

        return lines;
    }

    /// <summary>What a mark is, by the kind of column the scale gives.</summary>
    public static string ScaleLabel(long top)
    {
        return top > MostBoxes ? BlocksCaption : BoxesCaption;
    }

    /// <summary>Whether the scale draws a day as blocks of its kinds, not as one box for each review.</summary>
    public static bool UsesBlocks(long top)
    {
        return top > MostBoxes;
    }

    /// <summary>
    /// The boxes of a day, one for each review, as counts by kind in the order refused, incomplete, allowed. A day with more
    /// reviews than the top line holds keeps the first reviews that fit under it.
    /// </summary>
    public static IReadOnlyList<StatsReviewCount> BoxesOf(StatsDay day, long top)
    {
        var room = top;
        var boxes = new List<StatsReviewCount>();

        foreach(var count in day.Counts())
        {
            if(room <= 0)
                break;

            var drawn = (int)Math.Min(room, count.Count);

            boxes.Add(count with { Count = drawn });
            room -= drawn;
        }

        return boxes;
    }

    /// <summary>
    /// The blocks of a day from the baseline up, with no overlap and inside the top line. A busy day shares the scale among its
    /// kinds; every block is at least as high as its least, and what that adds is taken from the tallest.
    /// </summary>
    public static IReadOnlyList<ChartBlock> BlocksOf(StatsDay day, long top, double scaleHeight)
    {
        var counts = day.Counts();

        if(counts.Count == 0)
            return Array.Empty<ChartBlock>();

        var step = scaleHeight / top;
        var capped = day.Total > top;
        var least = capped ? Math.Max(LeastBlock, step - Gap) : LeastBlock;
        var room = scaleHeight - Gap - (Gap * (counts.Count - 1));
        var heights = new double[counts.Count];
        var totalHeight = 0.0;
        var tallest = 0;

        for(var i = 0; i < counts.Count; i++)
        {
            var raw = capped ? room * counts[i].Count / day.Total : (counts[i].Count * step) - Gap;
            var height = Math.Max(least, raw);

            heights[i] = height;
            totalHeight += height;
            if(height > heights[tallest])
                tallest = i;
        }

        var excess = totalHeight - room;

        if(excess > 0)
            heights[tallest] = Math.Max(least, heights[tallest] - excess);

        var blocks = new List<ChartBlock>(counts.Count);

        for(var i = 0; i < counts.Count; i++)
        {
            blocks.Add(new ChartBlock(counts[i].Kind, heights[i]));
        }

        return blocks;
    }

    /// <summary>The height of a day's column, from the baseline to its highest block or box.</summary>
    public static double ColumnHeight(StatsDay day, long top, double scaleHeight)
    {
        var step = scaleHeight / top;

        if(day.Total == 0)
            return Math.Max(LeastBlock, step - Gap);

        if(!UsesBlocks(top))
            return (Math.Min(day.Total, top) * step) - Gap;

        var blocks = BlocksOf(day, top, scaleHeight);
        var total = 0.0;

        foreach(var block in blocks)
        {
            total += block.Height;
        }

        return total + (Gap * (blocks.Count - 1));
    }

    /// <summary>The space above the top line: for the chart's own line, and for a busy day's total.</summary>
    public static double SpaceAbove(bool capped, int captionLines)
    {
        return (capped ? 60 : 30) + (CaptionLine * (Math.Max(1, captionLines) - 1));
    }

    /// <summary>What stands over a day taller than the top line: the reviews not drawn when the scale draws boxes, else its count.</summary>
    public static string TotalText(StatsDay day, long top)
    {
        return UsesBlocks(top) ? day.ReviewsText : $"{day.Total - top} more";
    }

    /// <summary>
    /// The words over the days above the top line, centred where they fit. A label shifted into another day's column keeps its
    /// own column's centre as an anchor. When two labels come within 8 of each other, the lesser day's is left out.
    /// </summary>
    public static IReadOnlyList<ChartLabel> TotalLabels(IReadOnlyList<StatsDay> days, long top, ChartFrame frame, Func<string, double> width)
    {
        var placed = new List<PlacedChartLabel>();
        var busiest = BusiestDays(days, top);

        foreach(var day in busiest)
        {
            var text = TotalText(days[day], top);
            var size = width(text);
            var centre = frame.BoxLeft(day) + (frame.Box / 2);
            var left = Math.Clamp(centre - (size / 2), ChartFrame.Gutter, Math.Max(ChartFrame.Gutter, frame.Width - size));
            var anchor = Math.Abs(left + (size / 2) - centre) >= frame.Column / 2 ? centre : (double?)null;

            if(!OverlapsPlaced(placed, left, size))
                placed.Add(new PlacedChartLabel(new ChartLabel { Text = text, Left = left, Strong = true, Day = day, Anchor = anchor }, left + size));
        }

        var labels = new List<ChartLabel>(placed.Count);

        foreach(var item in placed)
        {
            labels.Add(item.Label);
        }

        StableSort.Sort(labels, CompareLabelsByDay);
        return labels;
    }

    /// <summary>
    /// The dates under the baseline: the Monday of each week, the chosen day's date, and "Today". The chosen day's date wins:
    /// "Today" is left out when the two would come within 8 of each other.
    /// </summary>
    public static IReadOnlyList<ChartLabel> DateLabels(IReadOnlyList<StatsDay> days, int selected, ChartFrame frame, Func<string, double> width)
    {
        var labels = new List<ChartLabel>();
        var last = days.Count - 1;
        var chosen = selected == last ? (ChartLabel?)null : DateOf(days, selected, frame, width);

        for(var i = 0; i < days.Count; i++)
        {
            if(i == last)
            {
                AddToday(labels, frame, width, chosen);
            }
            else if(i == selected && chosen.HasValue)
            {
                labels.Add(chosen.Value);
            }
            else if(i < last - 2 && Math.Abs(i - selected) > 2 && days[i].Date.DayOfWeek == DayOfWeek.Monday)
            {
                labels.Add(new ChartLabel { Text = DateText(days[i]), Left = frame.BoxLeft(i), Strong = false, Day = i });
            }
        }

        return labels;
    }

    private static long FourthHighestTotal(IReadOnlyList<StatsDay> days)
    {
        if(days.Count <= 3)
            return 0;

        var totals = new List<long>(days.Count);

        foreach(var day in days)
        {
            totals.Add(day.Total);
        }

        StableSort.Sort(totals, CompareTotalsDescending);
        return totals[3];
    }

    private static int CompareTotalsDescending(long left, long right)
    {
        return right.CompareTo(left);
    }

    private static List<int> BusiestDays(IReadOnlyList<StatsDay> days, long top)
    {
        var busiest = new List<int>();

        for(var i = 0; i < days.Count; i++)
        {
            if(days[i].Total > top)
                busiest.Add(i);
        }

        var order = new BusiestDayOrder(days);

        StableSort.Sort(busiest, order.Compare);
        return busiest;
    }

    private static bool OverlapsPlaced(List<PlacedChartLabel> placed, double left, double size)
    {
        foreach(var other in placed)
        {
            if(left < other.Right + Closest && left + size > other.Label.Left - Closest)
                return true;
        }

        return false;
    }

    private static int CompareLabelsByDay(ChartLabel left, ChartLabel right)
    {
        return left.Day.CompareTo(right.Day);
    }

    private static ChartLabel DateOf(IReadOnlyList<StatsDay> days, int day, ChartFrame frame, Func<string, double> width)
    {
        var text = DateText(days[day]);

        return new ChartLabel { Text = text, Left = frame.BoxLeft(day) + (frame.Box / 2) - (width(text) / 2), Strong = true, Day = day };
    }

    private static void AddToday(List<ChartLabel> labels, ChartFrame frame, Func<string, double> width, ChartLabel? chosen)
    {
        var last = frame.Days - 1;
        var left = frame.BoxLeft(last) + frame.Box - width("Today");

        if(chosen.HasValue && left - (chosen.Value.Left + width(chosen.Value.Text)) < Closest)
            return;

        labels.Add(new ChartLabel { Text = "Today", Left = left, Strong = true, Day = last });
    }

    private static string DateText(StatsDay day)
    {
        return day.Date.ToString("d MMM", CultureInfo.InvariantCulture);
    }
}