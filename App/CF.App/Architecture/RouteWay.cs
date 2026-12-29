using System.Collections.Generic;

namespace CF.App.Architecture;

/// <summary>
/// A line worked out as a path at right angles: its points in order, and the last of them.
/// </summary>
internal sealed class RouteWay
{
    public RouteWay(List<DiagramPoint> points, DiagramPoint end)
    {
        Points = points;
        End = end;
    }

    public List<DiagramPoint> Points { get; }

    public DiagramPoint End { get; }
}