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

    /// <summary>How many passes the trail holds: the number of the pass that comes next, counted from 0.</summary>
    public int Count
    {
        get
        {
            return _passes.Count;
        }
    }

    /// <summary>
    /// A change of a pass, placed in the original text with the text that replaced it there. A change made inside text an earlier
    /// pass wrote covers the whole part of the original that pass replaced.
    /// </summary>
    /// <param name="edit">The change, in the text the pass was made on.</param>
    /// <param name="pass">The pass, counted from 0.</param>
    public TextEdit InOriginal(TextEdit edit, int pass)
    {
        var start = edit.Start;
        var end = edit.End;

        for(var i = pass - 1; i >= 0; i--)
        {
            start = _passes[i].ToOld(start);
            end = _passes[i].ToOldEnd(end);
        }

        return new TextEdit(start, end - start, edit.NewText);
    }
}