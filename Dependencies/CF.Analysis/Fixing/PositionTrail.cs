using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// Follows a position through every pass of a fix: from the text now back to the original, and from the original forward.
/// </summary>
internal sealed class PositionTrail
{
    private readonly List<PositionMap> _passes = new List<PositionMap>();

    /// <summary>Adds the changes of one more pass.</summary>
    /// <param name="map">The map of the pass.</param>
    public void Add(PositionMap map)
    {
        _passes.Add(map);
    }

    /// <summary>The position in the original text of a position of the text now.</summary>
    /// <param name="position">The position in the text now.</param>
    public int ToOriginal(int position)
    {
        for(var i = _passes.Count - 1; i >= 0; i--)
        {
            position = _passes[i].ToOld(position);
        }

        return position;
    }

    /// <summary>The position in the text now of a position of the original text.</summary>
    /// <param name="position">The position in the original text.</param>
    public int ToNow(int position)
    {
        foreach(var pass in _passes)
        {
            position = pass.ToNew(position);
        }

        return position;
    }
}