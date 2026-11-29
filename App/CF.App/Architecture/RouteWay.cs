using System.Collections.Generic;

namespace CF.App.Architecture;

internal sealed record RouteWay(List<DiagramPoint> Points, List<(DiagramPoint From, DiagramPoint To)> Runs, DiagramPoint Start, DiagramPoint End);