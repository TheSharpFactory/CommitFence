namespace CF.App.Architecture;

/// <summary>An arrow head: its point, and the way it points.</summary>
internal sealed record DiagramArrow(DiagramPoint Tip, ArrowPointing Pointing);