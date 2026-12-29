using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// One line of the diagram: its corners (the view rounds them by <see cref="Radius"/>) and its arrow. A record, because a line
/// that moves is a copy of it with other corners.
/// </summary>
internal sealed record DiagramLine
{
    public StructureDirection Direction { get; init; }

    public DiagramLineKind Kind { get; init; }

    public IReadOnlyList<DiagramPoint> Points { get; init; }

    public DiagramArrow Arrow { get; init; }

    /// <summary>How much the view rounds the corners.</summary>
    public double Radius { get; init; } = 8;
}