namespace CF.Analysis.Fixing;

/// <summary>
/// Runs the proofs on a fixed text, one after the other, and stops at the first that fails.
/// </summary>
internal static class FixProofs
{
    /// <summary>
    /// The reason the fixed text is not accepted, or nothing when every proof passes.
    /// </summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static string Check(ProofInput input)
    {
        var reason = SyntaxProof.Check(input.Fixed.Tree);

        if(reason == null)
            reason = TokenProof.Check(input);

        if(reason == null)
            reason = ValueProof.Check(input);

        if(reason == null)
            reason = ElseProof.Check(input);

        if(reason == null)
            reason = NameProof.Check(input);

        if(reason == null)
            reason = OtherRulesProof.Check(input);

        return reason;
    }

    /// <summary>
    /// The places a proof that knows its places refuses, each with its reason; the run is made again without them, with no search
    /// for the places that fail. None when every such proof passes.
    /// </summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static NotFixedPlaces Refused(ProofInput input)
    {
        return CapturedTextProof.Refused(input);
    }
}