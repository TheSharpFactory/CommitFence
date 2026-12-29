using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>An allowed direction between the chosen module and another module of its row.</summary>
internal sealed class SameRowUse
{
    public StructureDirection Direction { get; init; }

    public DiagramLineKind Kind { get; init; }

    /// <summary>The other module of the row.</summary>
    public string Partner { get; init; }

    /// <summary>-1 for a module on the left, 1 on the right.</summary>
    public int Side { get; init; }

    /// <summary>The places between the two modules: one for neighbours.</summary>
    public int Distance { get; init; }
}