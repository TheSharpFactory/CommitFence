using System;
using System.Collections.Generic;
using CF.Core.Collections;

namespace CF.App.Architecture;

/// <summary>
/// Routes the lines of one side of the chosen module (its users above it, or what it may use below it). Rows are worked
/// from the far end towards the chosen module, so a line's order is settled where it starts and never changes: no two
/// lines can cross.
/// </summary>
internal sealed class SideRouter
{
    private static double Step { get; } = DiagramLayout.PlaceStep;
    private static double Clear { get; } = DiagramLayout.Clear;

    private readonly RowGrid _grid;
    private readonly int _side;
    private readonly int _chosenRow;
    private readonly double _chosenMiddle;

    public SideRouter(RowGrid grid, int side, int chosenRow, double chosenMiddle)
    {
        _grid = grid;
        _side = side;
        _chosenRow = chosenRow;
        _chosenMiddle = chosenMiddle;
    }

    /// <summary>Places each line in every row it passes and lets it meet the chosen module between the two limits.</summary>
    public List<Route> Fan(List<Route> routes, double low, double high, double spacing)
    {
        if(routes.Count == 0)
            return routes;

        SeparateTwinLines(routes);
        var active = new List<Route>();

        foreach(var row in RowsToWork(routes))
        {
            Cross(active, row, routes.Count);
            foreach(var route in routes)
            {
                if(route.FarRow != row)
                    continue;

                route.X = route.FarX;
                route.At[row] = route.FarX;
                active.Add(route);
            }

            StableSort.Sort(active, CompareByX);
        }

        MeetTheChosenModule(active, low, high, spacing);
        return active;
    }

    private static int CompareByX(Route left, Route right)
    {
        return left.X.CompareTo(right.X);
    }

    /// <summary>Gives each line the track it runs sideways on, in each gap; returns how much each gap must grow.</summary>
    public static Dictionary<int, double> AssignTracks(RowGrid grid, List<Route> routes)
    {
        var growth = new Dictionary<int, double>();
        var byGap = new SortedDictionary<int, List<RouteSpan>>();

        foreach(var route in routes)
        {
            var rows = new List<int>(route.At.Keys);

            for(var i = 0; i < rows.Count - 1; i++)
            {
                if(!byGap.TryGetValue(rows[i], out var spans))
                {
                    spans = new List<RouteSpan>();
                    byGap.Add(rows[i], spans);
                }

                spans.Add(new RouteSpan(route, route.At[rows[i]], route.At[rows[i + 1]]));
            }
        }

        foreach(var entry in byGap)
        {
            var gap = entry.Key;
            var spans = entry.Value;

            StableSort.Sort(spans, CompareSpans);

            var tracks = TracksOf(spans);
            var count = TrackCount(tracks);

            growth[gap] = Math.Max(0, ((count - 1) * 6) - (DiagramLayout.RowGap - grid.RoomAbove(gap + 1) - 16));
            for(var i = 0; i < spans.Count; i++)
            {
                spans[i].Route.Tracks[gap] = new TrackPlace(tracks[i], count);
            }
        }

        return growth;
    }

    private static int CompareSpans(RouteSpan left, RouteSpan right)
    {
        var from = left.From.CompareTo(right.From);

        return from != 0 ? from : left.To.CompareTo(right.To);
    }

    private static int TrackCount(int[] tracks)
    {
        var highest = 0;

        foreach(var track in tracks)
        {
            highest = Math.Max(highest, track);
        }

        return highest + 1;
    }

    /// <summary>Turns a track's number into a height, once the rows have moved down where a gap grew.</summary>
    public static void PlaceTracks(RowGrid grid, List<Route> routes)
    {
        foreach(var route in routes)
        {
            foreach(var entry in route.Tracks)
            {
                var gap = entry.Key;
                var slot = entry.Value;
                var top = grid.RowTop[gap] + DiagramLayout.BoxHeight;
                var bottom = grid.RowTop[gap + 1] - grid.RoomAbove(gap + 1);
                var spacing = slot.Count > 1 ? Math.Clamp((bottom - top - 16) / (slot.Count - 1), 6, 12) : 0;

                route.TrackY[gap] = ((top + bottom) / 2) - ((slot.Count - 1) / 2.0 * spacing) + (slot.Track * spacing);
            }
        }
    }

    /// <summary>
    /// The line as a path at right angles: straight down, sideways on its track, straight down again, row by row. A start
    /// below the module's edge (headroom) leaves room for an arrow there.
    /// </summary>
    public static RouteWay Way(RowGrid grid, Route route, double headroom)
    {
        var rows = new List<int>(route.At.Keys);
        var x = route.At[rows[0]];
        var start = new DiagramPoint(x, grid.RowTop[rows[0]] + DiagramLayout.BoxHeight + headroom);
        var points = new List<DiagramPoint> { start };

        for(var i = 1; i < rows.Count; i++)
        {
            var target = route.At[rows[i]];
            var into = grid.RowTop[rows[i]] - DiagramLayout.ArrowGap;

            if(Math.Abs(target - x) >= .5)
            {
                var track = route.TrackY[rows[i - 1]];

                points.Add(new DiagramPoint(x, track));
                points.Add(new DiagramPoint(target, track));
                x = target;
            }

            points.Add(new DiagramPoint(x, into));
            if(i < rows.Count - 1)
                points.Add(new DiagramPoint(x, grid.RowTop[rows[i]] + DiagramLayout.BoxHeight));
        }

        var simple = Straighten(points);
        var end = simple[simple.Count - 1];

        return new RouteWay(simple, RunsOf(simple), new DiagramPoint(simple[0].X, grid.RowTop[rows[0]] + DiagramLayout.BoxHeight), end);
    }

    public static List<DiagramRun> RunsOf(IReadOnlyList<DiagramPoint> points)
    {
        var runs = new List<DiagramRun>();

        for(var i = 0; i < points.Count - 1; i++)
        {
            if(Math.Abs(points[i].X - points[i + 1].X) > .01 || Math.Abs(points[i].Y - points[i + 1].Y) > .01)
                runs.Add(new DiagramRun(points[i], points[i + 1]));
        }

        return runs;
    }

    private static List<DiagramPoint> Straighten(List<DiagramPoint> points)
    {
        var result = new List<DiagramPoint>();

        foreach(var point in points)
        {
            if(result.Count > 0 && Math.Abs(result[result.Count - 1].X - point.X) < .01 && Math.Abs(result[result.Count - 1].Y - point.Y) < .01)
                continue;

            if(result.Count > 1 && Math.Abs(result[result.Count - 2].X - result[result.Count - 1].X) < .01 && Math.Abs(result[result.Count - 1].X - point.X) < .01)
                result.RemoveAt(result.Count - 1);

            result.Add(point);
        }

        return result;
    }

    private static int[] TracksOf(List<RouteSpan> spans)
    {
        var tracks = new int[spans.Count];
        var i = 0;

        while(i < spans.Count)
        {
            var direction = Direction(spans[i]);
            var j = i;

            if(direction > 0)
            {
                while(j + 1 < spans.Count && Direction(spans[j + 1]) > 0 && spans[j + 1].From < spans[j].To + 12)
                    j++;

                for(var k = i; k <= j; k++)
                {
                    tracks[k] = j - k;
                }
            }
            else if(direction < 0)
            {
                while(j + 1 < spans.Count && Direction(spans[j + 1]) < 0 && spans[j + 1].To < spans[j].From + 12)
                    j++;

                for(var k = i; k <= j; k++)
                {
                    tracks[k] = k - i;
                }
            }

            i = j + 1;
        }

        return tracks;
    }

    private static int Direction(RouteSpan span)
    {
        return span.To - span.From > .5 ? 1 : span.From - span.To > .5 ? -1 : 0;
    }

    // Two lines that end at one module's edge (the red one and the line between the same two modules) stand 18 apart.
    private static void SeparateTwinLines(List<Route> routes)
    {
        foreach(var route in routes)
        {
            if(HasTwin(route, routes))
                route.FarX += route.Kind == RouteKind.Breach ? 9 : -9;
        }
    }

    private static bool HasTwin(Route route, List<Route> routes)
    {
        foreach(var other in routes)
        {
            if(other != route && string.CompareOrdinal(other.Far, route.Far) == 0)
                return true;
        }

        return false;
    }

    private IEnumerable<int> RowsToWork(List<Route> routes)
    {
        var end = routes[0].FarRow;

        for(var i = 1; i < routes.Count; i++)
        {
            var row = routes[i].FarRow;

            end = _side < 0 ? Math.Min(end, row) : Math.Max(end, row);
        }

        for(var row = end; row != _chosenRow; row -= _side)
        {
            yield return row;
        }
    }

    // The lines already started keep their order and take places of their own in this row, as near as they can to a
    // straight way to the chosen module.
    private void Cross(List<Route> active, int row, int total)
    {
        var wanted = new List<double>(active.Count);

        foreach(var route in active)
        {
            var share = (double)Math.Abs(row - route.FarRow) / Math.Abs(_chosenRow - route.FarRow);

            route.Ideal = route.FarX + ((_chosenMiddle - route.FarX) * share);
            wanted.Add(route.Ideal);
        }

        var places = PlacesIn(row, Math.Max(active.Count, total));
        var chosen = Nearest(wanted, places);

        KeepSmallSteps(active, row, chosen);
        for(var i = 0; i < active.Count; i++)
        {
            active[i].X = chosen[i];
            active[i].At[row] = chosen[i];
        }
    }

    // A step sideways of less than 12 reads as a slip: the line keeps its place from the row before when that place is
    // clear of the row's modules, out of the red line's way and at least 16 from its neighbours.
    private void KeepSmallSteps(List<Route> active, int row, double[] chosen)
    {
        for(var i = 0; i < chosen.Length; i++)
        {
            var before = active[i].X;
            var step = Math.Abs(chosen[i] - before);

            if(step >= 12 || step < .5)
                continue;

            var clear = ClearsModules(row, before);
            var allowed = !_grid.Blocked.TryGetValue(row, out var limit) || before <= limit;
            var roomBefore = i == 0 || before - chosen[i - 1] >= 16;
            var roomAfter = i == chosen.Length - 1 || chosen[i + 1] - before >= 16;

            if(clear && allowed && roomBefore && roomAfter)
                chosen[i] = before;
        }
    }

    private bool ClearsModules(int row, double x)
    {
        foreach(var name in _grid.Rows[row])
        {
            var slot = _grid.Slots[name];

            if(!(x <= slot.X - Clear || x >= slot.Right + Clear))
                return false;
        }

        return true;
    }

    // In each gap between two modules, from the gap's middle outwards every 24, at least 10 from either module; beyond each
    // end of the row, 16 out and then every 24. A line never runs behind a module.
    private List<double> PlacesIn(int row, int lines)
    {
        var names = _grid.Rows[row];
        var places = new List<double>();

        for(var i = 0; i < names.Count - 1; i++)
        {
            var from = _grid.Slots[names[i]].Right + Clear;
            var to = _grid.Slots[names[i + 1]].X - Clear;
            var middle = (from + to) / 2;

            for(var j = 0; middle + (j * Step) <= to + .01; j++)
            {
                places.Add(middle + (j * Step));
                if(j > 0)
                    places.Add(middle - (j * Step));
            }
        }

        var ends = Math.Max(24, lines + 2);
        var left = _grid.Slots[names[0]].X;
        var right = _grid.Slots[names[names.Count - 1]].Right;
        var all = new List<double>(places);

        for(var i = 0; i < ends; i++)
        {
            all.Add(left - 16 - (i * Step));
            all.Add(right + 16 + (i * Step));
        }

        var open = new List<double>(all.Count);
        var blocked = _grid.Blocked.TryGetValue(row, out var limit);

        foreach(var x in all)
        {
            if(!blocked || x <= limit)
                open.Add(x);
        }

        StableSort.Sort(open, ComparePositions);

        var inside = new List<double>();

        foreach(var x in open)
        {
            if(x > -14)
                inside.Add(x);
        }

        return inside.Count >= lines ? inside : open;
    }

    private static int ComparePositions(double left, double right)
    {
        return left.CompareTo(right);
    }

    /// <summary>With the lines' order kept, the places that together are nearest to where each line would like to be.</summary>
    private static double[] Nearest(List<double> wanted, List<double> places)
    {
        var n = wanted.Count;
        var m = places.Count;
        var cost = new double[n + 1, m + 1];

        for(var i = 1; i <= n; i++)
        {
            for(var j = 0; j <= m; j++)
            {
                cost[i, j] = 1e12;
            }
        }

        for(var i = 1; i <= n; i++)
        {
            for(var j = i; j <= m; j++)
            {
                cost[i, j] = Math.Min(cost[i, j - 1], cost[i - 1, j - 1] + Math.Abs(places[j - 1] - wanted[i - 1]));
            }
        }

        var got = new double[n];
        var line = n;

        for(var j = m; line > 0 && j > 0; j--)
        {
            if(cost[line, j] != cost[line, j - 1])
            {
                got[line - 1] = places[j - 1];
                line--;
            }
        }

        return got;
    }

    // The lines meet the chosen module in their order, each as near as it can be to the place it comes from, kept inside
    // the limits (clear of the module's corners and of the red bracket's end).
    private void MeetTheChosenModule(List<Route> active, double low, double high, double spacing)
    {
        var count = active.Count;
        var at = new List<double>(count);

        foreach(var route in active)
        {
            at.Add(Math.Max(low, Math.Min(high, route.X)));
        }

        for(var i = 1; i < count; i++)
        {
            at[i] = Math.Max(at[i], at[i - 1] + spacing);
        }

        if(at[count - 1] > high)
        {
            at[count - 1] = high;
            for(var i = count - 2; i >= 0; i--)
            {
                at[i] = Math.Min(at[i], at[i + 1] - spacing);
            }
        }

        for(var i = 0; i < count; i++)
        {
            active[i].At[_chosenRow] = at[i];
        }
    }
}