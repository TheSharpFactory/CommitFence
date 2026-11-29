using System;

namespace CF.App.Dashboard;

/// <summary>The columns of the chart: how wide the chart is and how many days it holds.</summary>
internal readonly record struct ChartFrame
{
    public ChartFrame(double width, int days)
    {
        Width = width;
        Days = days;
    }

    public static double Gutter { get; } = 40;

    public double Width { get; }

    public int Days { get; }

    public double Column
    {
        get { return (Width - Gutter) / Days; }
    }

    public double Box
    {
        get { return Math.Clamp(Column - 6, 10, 26); }
    }

    /// <summary>The left edge of the boxes of a day.</summary>
    public double BoxLeft(int day)
    {
        return Gutter + ((Column - Box) / 2) + (day * Column);
    }
}