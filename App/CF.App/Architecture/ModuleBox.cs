namespace CF.App.Architecture;

internal sealed record ModuleBox(string Name, int Row, double X, double Y, double Width)
{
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