namespace CF.App.Architecture;

/// <summary>A row of the diagram: its number counted from the top (the list's layer), where it starts, and whether the chosen module stands in it.</summary>
internal sealed record LayerMark(int Number, double Top, bool HoldsChosen);