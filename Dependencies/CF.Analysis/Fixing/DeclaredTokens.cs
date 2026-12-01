using System.Collections.Generic;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// The tokens the places of a run declared they add and remove, taken together, for the places that start inside a span of the
/// original text and are not one given place: what the other places may have changed in text that the one place also reads.
/// </summary>
internal sealed class DeclaredTokens
{
    private DeclaredTokens()
    {
    }

    /// <summary>The tokens the other places declared they add.</summary>
    public List<string> Added { get; } = new List<string>();

    /// <summary>The tokens the other places declared they remove.</summary>
    public List<string> Removed { get; } = new List<string>();

    /// <summary>The tokens declared by every place taken in the run that starts inside the span, but this one.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    /// <param name="place">The place left out.</param>
    /// <param name="span">The span of the original text.</param>
    public static DeclaredTokens ApartFrom(ProofInput input, TakenPlace place, TextSpan span)
    {
        var declared = new DeclaredTokens();

        foreach(var other in input.Context.Taken)
        {
            if(ReferenceEquals(other, place) || !span.Contains(other.OriginalStart))
                continue;

            declared.Added.AddRange(other.Write.Added);
            declared.Removed.AddRange(other.Write.Removed);
        }

        return declared;
    }
}