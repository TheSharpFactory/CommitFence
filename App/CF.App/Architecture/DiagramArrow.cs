namespace CF.App.Architecture;

/// <summary>An arrow head: its point, and the way it points.</summary>
internal sealed record DiagramArrow
{
    public DiagramArrow(DiagramPoint tip, ArrowPointing pointing)
    {
        Tip = tip;
        Pointing = pointing;
    }

    public DiagramPoint Tip { get; init; }

    public ArrowPointing Pointing { get; init; }
}