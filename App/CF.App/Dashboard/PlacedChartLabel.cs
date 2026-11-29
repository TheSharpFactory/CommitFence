namespace CF.App.Dashboard;

/// <summary>
/// A chart total label already placed above the plot, paired with its right edge for spacing checks.
/// </summary>
internal readonly struct PlacedChartLabel
{
    public PlacedChartLabel(ChartLabel label, double right)
    {
        Label = label;
        Right = right;
    }

    public ChartLabel Label { get; }

    public double Right { get; }
}