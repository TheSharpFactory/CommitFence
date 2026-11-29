using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// One line of the diagram: its corners (the view rounds them by <paramref name="Radius"/>), its arrow and, for the
/// line of a use that breaks a direction, where its word stands.
/// </summary>
internal sealed record DiagramLine(StructureDirection Direction, DiagramLineKind Kind, IReadOnlyList<DiagramPoint> Points,
    DiagramArrow Arrow, double Radius = 8, DiagramPoint? Word = null);