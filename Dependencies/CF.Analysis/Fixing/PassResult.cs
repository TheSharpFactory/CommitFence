using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// What one pass took: the places and their changes, which do not touch one another.
/// </summary>
internal sealed class PassResult
{
    /// <summary>The places whose changes were taken.</summary>
    public List<TakenPlace> Taken { get; } = new List<TakenPlace>();

    /// <summary>The places whose changes touch a change taken, which wait for the next pass.</summary>
    public List<PlaceKey> Waiting { get; } = new List<PlaceKey>();

    /// <summary>The changes taken, in no order.</summary>
    public List<TextEdit> Edits { get; } = new List<TextEdit>();

    /// <summary>Takes a place with its changes.</summary>
    /// <param name="place">The place.</param>
    /// <param name="edits">Its changes.</param>
    public void Take(TakenPlace place, IReadOnlyList<TextEdit> edits)
    {
        Taken.Add(place);
        Edits.AddRange(edits);
    }
}