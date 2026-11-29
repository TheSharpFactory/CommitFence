using System.Collections.Generic;

namespace CF.App.Architecture;

/// <summary>One line of one side of the chosen module, from the far module to the chosen one, as it is being worked out.</summary>
internal sealed class Route
{
    public Route(RouteKind kind, string far, int farRow, double farX)
    {
        Kind = kind;
        Far = far;
        FarRow = farRow;
        FarX = farX;
    }

    public RouteKind Kind { get; }

    public string Far { get; }

    public int FarRow { get; }

    public double FarX { get; set; }

    public double X { get; set; }

    public double Ideal { get; set; }

    /// <summary>Where the line crosses each row it passes, by row, from the upper end to the lower one.</summary>
    public SortedDictionary<int, double> At { get; } = new SortedDictionary<int, double>();

    /// <summary>For each gap (named by the row above it), the line's track in it and how many tracks the gap holds.</summary>
    public Dictionary<int, (int Track, int Count)> Tracks { get; } = new Dictionary<int, (int, int)>();

    public Dictionary<int, double> TrackY { get; } = new Dictionary<int, double>();
}