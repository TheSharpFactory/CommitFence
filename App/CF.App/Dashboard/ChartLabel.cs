namespace CF.App.Dashboard;

/// <summary>A text under or over the plot: its left edge, whether it is the strong kind, and the day it belongs to.</summary>
internal readonly struct ChartLabel
{
    public string Text { get; init; }

    public double Left { get; init; }

    public bool Strong { get; init; }

    public int Day { get; init; }

    /// <summary>The centre of the label's own column, for a label shifted into another day's column; nothing otherwise.</summary>
    public double? Anchor { get; init; }
}