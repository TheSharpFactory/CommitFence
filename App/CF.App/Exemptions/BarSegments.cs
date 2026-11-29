namespace CF.App.Exemptions;

/// <summary>
/// The widths of the two segments of an exemption bar: the neutral one and the red one after it. It takes the place of the
/// tuple (double Neutral, double Red) that the bar and its tests read.
/// </summary>
internal sealed class BarSegments
{
    public BarSegments(double neutral, double red)
    {
        Neutral = neutral;
        Red = red;
    }

    public double Neutral { get; }

    public double Red { get; }
}