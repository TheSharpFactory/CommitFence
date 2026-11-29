using Avalonia.Media;

namespace CF.App.Dashboard;

/// <summary>
/// The drawing surface and scale frame shared while rendering one dashboard chart frame.
/// </summary>
internal sealed class ChartPlot
{
    public ChartPlot(DrawingContext context, ChartFrame frame, double baseline, long top)
    {
        Context = context;
        Frame = frame;
        Baseline = baseline;
        Top = top;
    }

    public DrawingContext Context { get; }

    public ChartFrame Frame { get; }

    public double Baseline { get; }

    public long Top { get; }
}