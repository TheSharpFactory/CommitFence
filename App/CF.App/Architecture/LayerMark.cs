namespace CF.App.Architecture;

/// <summary>A row of the diagram: its number counted from the top (the list's layer), where it starts, and whether the chosen module stands in it.</summary>
internal sealed record LayerMark
{
    public LayerMark(int number, double top, bool holdsChosen)
    {
        Number = number;
        Top = top;
        HoldsChosen = holdsChosen;
    }

    public int Number { get; init; }

    public double Top { get; init; }

    public bool HoldsChosen { get; init; }
}