using CF.App.Architecture;

namespace CF.App.Tests.Support;

/// <summary>
/// One straight part of a line of the diagram, from one of its points to the next.
/// </summary>
internal sealed class DiagramRun
{
    public DiagramRun(DiagramPoint from, DiagramPoint to)
    {
        From = from;
        To = to;
    }

    public DiagramPoint From { get; }

    public DiagramPoint To { get; }
}