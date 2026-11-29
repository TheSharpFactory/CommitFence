namespace CF.App.Architecture;

/// <summary>The room one module takes in the diagram. Its place can still move while the rows are being made.</summary>
internal sealed class Slot
{
    public Slot(double x, double width)
    {
        X = x;
        Width = width;
    }

    public double X { get; set; }

    public double Y { get; set; }

    public double Width { get; set; }

    public double Right
    {
        get { return X + Width; }
    }

    public double Middle
    {
        get { return X + (Width / 2); }
    }

    public double Bottom
    {
        get { return Y + DiagramLayout.BoxHeight; }
    }
}