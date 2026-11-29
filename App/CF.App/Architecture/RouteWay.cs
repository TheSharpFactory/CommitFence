using System.Collections.Generic;

namespace CF.App.Architecture;

/// <summary>
/// A line worked out as a path at right angles: its points, its straight runs, and where it starts and ends.
/// </summary>
internal sealed class RouteWay
{
    public RouteWay(List<DiagramPoint> points, List<DiagramRun> runs, DiagramPoint start, DiagramPoint end)
    {
        Points = points;
        Runs = runs;
        Start = start;
        End = end;
    }

    public List<DiagramPoint> Points { get; }

    public List<DiagramRun> Runs { get; }

    public DiagramPoint Start { get; }

    public DiagramPoint End { get; }
}