using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// One line of the diagram: its corners (the view rounds them by <see cref="Radius"/>), its arrow and, for the line of a use that
/// breaks a direction, where its word stands. A record, because a line that moves is a copy of it with other corners.
/// </summary>
internal sealed record DiagramLine
{
    public StructureDirection Direction { get; init; }

    public DiagramLineKind Kind { get; init; }

    public IReadOnlyList<DiagramPoint> Points { get; init; }

    public DiagramArrow Arrow { get; init; }

    /// <summary>How much the view rounds the corners.</summary>
    public double Radius { get; init; } = 8;

    /// <summary>Where the word of a line that breaks a direction stands; nothing for the other lines.</summary>
    public DiagramPoint? Word { get; init; }
}