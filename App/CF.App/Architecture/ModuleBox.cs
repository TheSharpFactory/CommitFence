namespace CF.App.Architecture;

/// <summary>
/// The box of one module in the diagram: its name, its row and where it stands. A record, because a box that moves is a copy of
/// it at another place.
/// </summary>
internal sealed record ModuleBox
{
    public string Name { get; init; }

    public int Row { get; init; }

    public double X { get; init; }

    public double Y { get; init; }

    public double Width { get; init; }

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