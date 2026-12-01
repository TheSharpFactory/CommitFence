using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// Puts keys in the order their places stand in the text: by position, then by kind.
/// </summary>
internal sealed class PlaceKeyOrder : IComparer<PlaceKey>
{
    /// <inheritdoc />
    public int Compare(PlaceKey left, PlaceKey right)
    {
        if(left.Start != right.Start)
            return left.Start.CompareTo(right.Start);

        return string.CompareOrdinal(left.Kind, right.Kind);
    }
}