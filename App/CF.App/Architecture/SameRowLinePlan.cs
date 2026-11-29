namespace CF.App.Architecture;

/// <summary>One line to draw between modules in the same row.</summary>
internal sealed class SameRowLinePlan
{
    public SameRowUse Use { get; init; }

    public Bracket Over { get; init; }

    public int Index { get; init; }

    public int Count { get; init; }
}