namespace CF.Analysis.Fixing;

/// <summary>
/// What the proofs compare: the original text and the fixed text, both walked, and everything the passes did to get from one
/// to the other.
/// </summary>
internal sealed class ProofInput
{
    /// <summary>The original text, walked.</summary>
    public FixWalk Original { get; init; }

    /// <summary>The fixed text, walked.</summary>
    public FixWalk Fixed { get; init; }

    /// <summary>What the run shares: what was asked, how positions moved, and the places taken.</summary>
    public FixContext Context { get; init; }
}