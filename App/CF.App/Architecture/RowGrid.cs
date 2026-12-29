using System;
using System.Collections.Generic;

namespace CF.App.Architecture;

/// <summary>The rows of modules with their places, as far as the routing needs to know them.</summary>
internal sealed class RowGrid
{
    public RowGrid(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        Rows = rows;
        for(var i = 0; i < rows.Count; i++)
        {
            foreach(var name in rows[i])
            {
                RowOf[name] = i;
            }
        }
    }

    public IReadOnlyList<IReadOnlyList<string>> Rows { get; }

    public Dictionary<string, Slot> Slots { get; } = new Dictionary<string, Slot>(StringComparer.Ordinal);

    public Dictionary<string, int> RowOf { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>The top of each row. The routing moves them down where a gap needs more room.</summary>
    public List<double> RowTop { get; } = new List<double>();

    /// <summary>For a row, the room kept free above it for the lines drawn over its modules.</summary>
    public Dictionary<int, double> Reserve { get; } = new Dictionary<int, double>();

    /// <summary>The room a row keeps above it, between the lines' tracks and its modules' top edge.</summary>
    public double RoomAbove(int row)
    {
        return Math.Max(DiagramLayout.ArrowGap, Reserve.GetValueOrDefault(row));
    }
}