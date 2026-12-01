namespace CF.Analysis.Fixing;

/// <summary>
/// The fifth proof, for a fix that rewrites a name: every name a writer or a plain form rewrote binds, in the fixed text, to the
/// same symbol as in the original. A writer or a plain form that rewrites more than one simple name (the type of a creation, a
/// comparison, a loop counter and its uses) brings its own proof, which this one runs for each place it wrote.
/// </summary>
internal static class NameProof
{
    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    public static string Check(ProofInput input)
    {
        foreach(var place in input.Context.Taken)
        {
            if(!place.Write.RewritesName)
                continue;

            var reason = CheckPlace(input, place);

            if(reason != null)
                return reason;
        }

        return null;
    }

    private static string CheckPlace(ProofInput input, TakenPlace place)
    {
        if(place.Write.UsesSimpleNameProof)
        {
            var reason = CheckSimpleName(input, place);

            if(reason != null)
                return reason;
        }

        foreach(var proof in place.Write.OwnNameProofs)
        {
            var reason = proof.CheckName(input, place);

            if(reason != null)
                return reason;
        }

        return null;
    }

    private static string CheckSimpleName(ProofInput input, TakenPlace place)
    {
        var before = NameSpots.Before(input.Original.Tree.GetRoot(), place.OriginalStart);

        if(before == null)
            return RunReasons.CodeChanged("the name at line " + input.Original.LineOf(place.OriginalStart) + " cannot be found again");

        var name = RunReasons.Quoted(NameSpots.WrittenNameOf(before));
        var line = input.Original.LineOf(before.SpanStart);
        var after = NameSpots.After(input.Fixed.Tree.GetRoot(), input.Context.Trail.ToNow(before.SpanStart));
        var symbolBefore = SymbolIdentity.BoundTo(input.Original.Model, before);
        var symbolAfter = SymbolIdentity.BoundTo(input.Fixed.Model, after);

        if(symbolBefore == null || symbolAfter == null)
            return RunReasons.CodeChanged("the name " + name + " at line " + line + " cannot be resolved");

        if(!SymbolIdentity.AreSame(symbolBefore, symbolAfter))
            return RunReasons.CodeChanged("the name " + name + " at line " + line + " would mean something else");

        return null;
    }
}