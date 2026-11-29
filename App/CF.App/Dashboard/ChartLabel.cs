namespace CF.App.Dashboard;

/// <summary>A text under or over the plot: its left edge, whether it is the strong kind, and the day it belongs to.</summary>
internal readonly record struct ChartLabel(string Text, double Left, bool Strong, int Day, double? Anchor = null);