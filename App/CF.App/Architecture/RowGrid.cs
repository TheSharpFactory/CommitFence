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

    /// <summary>For a row, the x past which no line may take a place (the red line's lane lies there).</summary>
    public Dictionary<int, double> Blocked { get; } = new Dictionary<int, double>();

    public bool EndsItsRow(string name)
    {
        var row = Rows[RowOf[name]];

        return string.CompareOrdinal(row[row.Count - 1], name) == 0;
    }

    /// <summary>For a row, the room kept free above it for the lines drawn over its modules.</summary>
    public Dictionary<int, double> Reserve { get; } = new Dictionary<int, double>();

    /// <summary>The room a row keeps above it, between the lines' tracks and its modules' top edge.</summary>
    public double RoomAbove(int row)
    {
        return Math.Max(DiagramLayout.ArrowGap, Reserve.GetValueOrDefault(row));
    }

    public Slot Last(int row)
    {
        var modules = Rows[row];

        return Slots[modules[modules.Count - 1]];
    }
}