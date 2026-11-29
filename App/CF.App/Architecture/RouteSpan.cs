namespace CF.App.Architecture;

/// <summary>The stretch a route crosses from one row to the next.</summary>
internal sealed class RouteSpan
{
    public RouteSpan(Route route, double from, double to)
    {
        Route = route;
        From = from;
        To = to;
    }

    public Route Route { get; }

    public double From { get; }

    public double To { get; }
}