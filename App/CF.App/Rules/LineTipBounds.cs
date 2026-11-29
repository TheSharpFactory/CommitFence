namespace CF.App.Rules;

/// <summary>
/// How high and how low the tip of a line link may reach in the Rules list, in the coordinates of the list's viewport. It
/// takes the place of the tuple (double Top, double Bottom) that the tip's placement reads.
/// </summary>
internal sealed class LineTipBounds
{
    public LineTipBounds(double top, double bottom)
    {
        Top = top;
        Bottom = bottom;
    }

    public double Top { get; }

    public double Bottom { get; }
}