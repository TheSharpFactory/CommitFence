namespace CF.App.Architecture;

internal readonly record struct DiagramPoint
{
    public DiagramPoint(double x, double y)
    {
        X = x;
        Y = y;
    }

    public double X { get; init; }

    public double Y { get; init; }
}