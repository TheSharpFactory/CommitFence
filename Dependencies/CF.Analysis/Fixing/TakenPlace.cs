using CF.Core.Code;

namespace CF.Analysis.Fixing;

/// <summary>
/// A place whose changes were taken in a pass, with where it starts in the original text.
/// </summary>
internal sealed class TakenPlace
{
    public TakenPlace(Artifact artifact, int originalStart, PlaceWrite write, int pass)
    {
        Artifact = artifact;
        OriginalStart = originalStart;
        Write = write;
        Pass = pass;
        Key = PlaceKey.Of(artifact, originalStart);
    }

    /// <summary>The artifact, as the pass read it.</summary>
    public Artifact Artifact { get; }

    /// <summary>The position where the place starts in the original text.</summary>
    public int OriginalStart { get; }

    /// <summary>What tells the place from every other: where it starts in the original text and what it is.</summary>
    public PlaceKey Key { get; }

    /// <summary>What was written for it.</summary>
    public PlaceWrite Write { get; }

    /// <summary>The pass that took it, counted from 0: its changes stand in the text that pass was made on.</summary>
    public int Pass { get; }
}