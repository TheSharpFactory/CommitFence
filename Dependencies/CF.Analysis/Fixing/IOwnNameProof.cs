namespace CF.Analysis.Fixing;

/// <summary>
/// A writer or a plain form that rewrites a name and proves it by itself: what it rewrote is not one simple name that must keep
/// its symbol, so the proof that fits it is its own. It is also marked <see cref="INameRewriting" />.
/// </summary>
internal interface IOwnNameProof
{
    /// <summary>The reason the fixed text does not keep the meaning of the place, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    /// <param name="place">The place this step wrote.</param>
    string CheckName(ProofInput input, TakenPlace place);
}