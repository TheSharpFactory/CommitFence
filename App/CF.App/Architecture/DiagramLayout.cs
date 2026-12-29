using System;
using System.Collections.Generic;
using CF.Core.Collections;
using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// Places the modules in rows and routes the chosen module's lines, with no interface code in it. Whatever the modules and
/// their allowed directions, no two lines cross or run on one another, none passes through a module, and the canvas holds
/// everything.
/// </summary>
internal sealed class DiagramLayout
{
    public static double BoxHeight { get; } = 36;
    public static double PlaceStep { get; } = 24;
    public static double Clear { get; } = 10;
    public static double RowGap { get; } = 56;
    public static double ArrowGap { get; } = 8;
    private static double UsesPin { get; } = 22;
    private static double MayUsePort { get; } = 16;
    private static double BracketStart { get; } = 16;
    private static double BracketStep { get; } = 10;

    private readonly List<DiagramLine> _lines = new List<DiagramLine>();
    private readonly Dictionary<string, ModuleBox> _boxes = new Dictionary<string, ModuleBox>(StringComparer.Ordinal);
    private readonly string _chosen;
    private readonly RowGrid _grid;
    private readonly List<SameRowUse> _sameRow = new List<SameRowUse>();
    private double _canvasWidth;

    /// <param name="parts">The modules, the chosen one, the directions and the width of the panel.</param>
    public DiagramLayout(DiagramLayoutParts parts)
    {
        _chosen = parts.Chosen;
        _grid = new RowGrid(parts.Layers.Rows);
        if(!parts.Layers.Level.ContainsKey(parts.Chosen))
            return;

        var chosenRow = _grid.RowOf[_chosen];
        var users = DirectionsAcrossRows(parts.Directions, chosenRow, true);
        var uses = DirectionsAcrossRows(parts.Directions, chosenRow, false);

        _sameRow.AddRange(FindSameRowUses(parts.Directions));
        PlaceRows(parts.Viewport, users.Count, uses.Count);
        RouteLines(users, uses);
        IncludeEverything();
    }

    private List<StructureDirection> DirectionsAcrossRows(IReadOnlyList<StructureDirection> directions, int chosenRow, bool incoming)
    {
        var found = new List<StructureDirection>();
        var seen = new HashSet<StructureDirection>();

        foreach(var edge in directions)
        {
            var near = incoming ? edge.To : edge.From;
            var far = incoming ? edge.From : edge.To;

            if(string.CompareOrdinal(near, _chosen) != 0 || !_grid.RowOf.TryGetValue(far, out var row))
                continue;

            if((incoming ? row < chosenRow : row > chosenRow) && seen.Add(edge))
                found.Add(edge);
        }

        return found;
    }

    public IReadOnlyDictionary<string, ModuleBox> Boxes
    {
        get { return _boxes; }
    }

    public IReadOnlyList<DiagramLine> Lines
    {
        get { return _lines; }
    }

    public double Width { get; private set; }

    public double Height { get; private set; }

    /// <summary>The rows, numbered from the top as the layers of the list are, each with its top and whether it holds the chosen module.</summary>
    public IReadOnlyList<LayerMark> Layers
    {
        get
        {
            var groups = new SortedDictionary<int, List<ModuleBox>>();

            foreach(var box in _boxes.Values)
            {
                if(!groups.TryGetValue(box.Row, out var row))
                {
                    row = new List<ModuleBox>();
                    groups.Add(box.Row, row);
                }

                row.Add(box);
            }

            var layers = new List<LayerMark>(groups.Count);

            foreach(var entry in groups)
            {
                layers.Add(MarkLayer(entry.Key, entry.Value));
            }

            return layers;
        }
    }

    private LayerMark MarkLayer(int row, List<ModuleBox> boxes)
    {
        var top = boxes[0].Y;
        var holdsChosen = false;

        foreach(var box in boxes)
        {
            top = Math.Min(top, box.Y);
            holdsChosen |= string.CompareOrdinal(box.Name, _chosen) == 0;
        }

        return new LayerMark(row + 1, top, holdsChosen);
    }

    public string Nearest(string selected, int horizontal, int vertical)
    {
        var origin = _boxes[selected];
        var nearest = (string)null;
        var best = double.PositiveInfinity;

        foreach(var box in _boxes.Values)
        {
            var advance = horizontal != 0 ? (box.Middle - origin.Middle) * horizontal : (box.Y - origin.Y) * vertical;

            if(!(advance > 0))
                continue;

            var distance = Distance(box, origin, horizontal != 0);
            var byDistance = distance.CompareTo(best);

            if(nearest == null || byDistance < 0 || (byDistance == 0 && string.CompareOrdinal(box.Name, nearest) < 0))
            {
                nearest = box.Name;
                best = distance;
            }
        }

        return nearest;
    }

    private static double Distance(ModuleBox to, ModuleBox from, bool horizontal)
    {
        var dx = to.Middle - from.Middle;
        var dy = to.Y - from.Y;

        return horizontal ? (dx * dx) + (4 * dy * dy) : (4 * dx * dx) + (dy * dy);
    }

    // Every line in the chosen module's row, the nearest partners first: the allowed directions to or from a module of the
    // row (modules that may use each other share a row).
    private List<SameRowUse> FindSameRowUses(IReadOnlyList<StructureDirection> directions)
    {
        var chosenRow = _grid.RowOf[_chosen];
        var row = new List<string>(_grid.Rows[chosenRow]);
        var found = new List<SameRowUse>();
        var seen = new HashSet<StructureDirection>();

        foreach(var edge in directions)
        {
            var outgoing = string.CompareOrdinal(edge.From, _chosen) == 0;

            if(!outgoing && string.CompareOrdinal(edge.To, _chosen) != 0)
                continue;

            if(string.CompareOrdinal(edge.From, edge.To) == 0 || !seen.Add(edge))
                continue;

            var partner = outgoing ? edge.To : edge.From;

            if(_grid.RowOf.TryGetValue(partner, out var partnerRow) && partnerRow == chosenRow)
                found.Add(UseOf(edge, outgoing ? DiagramLineKind.Outgoing : DiagramLineKind.Incoming, partner, row));
        }

        StableSort.Sort(found, CompareSameRowUses);

        return found;
    }

    private static int CompareSameRowUses(SameRowUse left, SameRowUse right)
    {
        var byDistance = left.Distance.CompareTo(right.Distance);

        if(byDistance != 0)
            return byDistance;

        var byKind = ((int)left.Kind).CompareTo((int)right.Kind);

        return byKind != 0 ? byKind : string.CompareOrdinal(left.Partner, right.Partner);
    }

    private SameRowUse UseOf(StructureDirection direction, DiagramLineKind kind, string partner, List<string> row)
    {
        var apart = row.IndexOf(partner) - row.IndexOf(_chosen);

        return new SameRowUse
        {
            Direction = direction,
            Kind = kind,
            Partner = partner,
            Side = Math.Sign(apart),
            Distance = Math.Abs(apart)
        };
    }

    private List<SameRowUse> Over(int side)
    {
        var over = new List<SameRowUse>();

        foreach(var use in _sameRow)
        {
            if(use.Side == side && use.Distance > 1)
                over.Add(use);
        }

        return over;
    }

    private int CountOver(int side, string partner = null)
    {
        var count = 0;

        foreach(var use in _sameRow)
        {
            if(use.Side == side && use.Distance > 1 && (partner == null || string.CompareOrdinal(use.Partner, partner) == 0))
                count++;
        }

        return count;
    }

    private double WidthOf(string name, int users, int uses)
    {
        // A name's width: Cascadia Mono sets 13 pixel text 7.62 wide a character; 7.7 leaves room for the faces that stand in for it.
        var width = (name.Length * 7.7) + 22;

        if(string.CompareOrdinal(name, _chosen) != 0)
            return RoomForEnds(name, width);

        var above = users + CountOver(-1) + CountOver(1);

        return Math.Max(width + 2, Math.Max((uses * MayUsePort) + 24, (above * UsesPin) + 24));
    }

    // A module at the far end of lines over the row keeps a port of its own for each.
    private double RoomForEnds(string name, double width)
    {
        var ends = Math.Max(CountOver(-1, name), CountOver(1, name));

        return Math.Max(width, (ends * UsesPin) + 20);
    }

    // Every layer is one row, never wrapped. A row of n modules is spread over the canvas: each module in the middle of its
    // own n-th when that leaves at least 32 between neighbours and both outer modules inside the canvas, otherwise evenly
    // spaced, at least 20 apart, filling the width.
    private void PlaceRows(double viewport, int users, int uses)
    {
        var widths = new Dictionary<string, double>(StringComparer.Ordinal);
        var need = 0.0;

        foreach(var row in _grid.Rows)
        {
            foreach(var name in row)
            {
                widths.Add(name, WidthOf(name, users, uses));
            }

            need = Math.Max(need, Math.Ceiling(RowWidth(row, widths) + (20 * (row.Count - 1)) + 16));
        }

        _canvasWidth = Math.Max(viewport, need);
        var top = 0.0;

        foreach(var row in _grid.Rows)
        {
            var slots = SpreadRow(row, widths, _canvasWidth);

            for(var i = 0; i < row.Count; i++)
            {
                slots[i].Y = top;
                _grid.Slots[row[i]] = slots[i];
            }

            _grid.RowTop.Add(top);
            top += BoxHeight + RowGap;
        }

        Height = top - RowGap;
    }

    private static double RowWidth(IReadOnlyList<string> row, Dictionary<string, double> widths)
    {
        var width = 0.0;

        foreach(var name in row)
        {
            width += widths[name];
        }

        return width;
    }

    private static List<Slot> SpreadRow(IReadOnlyList<string> row, Dictionary<string, double> widths, double room)
    {
        var n = row.Count;
        var column = (room - 16) / n;
        var even = column >= widths[row[0]] && column >= widths[row[n - 1]];

        for(var i = 0; i < n - 1; i++)
        {
            even &= column - ((widths[row[i]] + widths[row[i + 1]]) / 2) >= 32;
        }

        var slots = new List<Slot>(n);

        if(even)
        {
            for(var i = 0; i < n; i++)
            {
                var width = widths[row[i]];

                slots.Add(new Slot(8 + ((i + .5) * column) - (width / 2), width));
            }

            return slots;
        }

        var sum = RowWidth(row, widths);
        var gap = n > 1 ? Math.Max(20, (room - 16 - sum) / (n - 1)) : 0;
        var x = (room - sum - (gap * (n - 1))) / 2;

        foreach(var name in row)
        {
            slots.Add(new Slot(x, widths[name]));
            x += widths[name] + gap;
        }

        return slots;
    }

    private void RouteLines(List<StructureDirection> users, List<StructureDirection> uses)
    {
        var chosenRow = _grid.RowOf[_chosen];
        var chosen = _grid.Slots[_chosen];
        var above = new List<Route>(users.Count);
        var below = new List<Route>(uses.Count);

        foreach(var edge in users)
        {
            above.Add(NewRoute(edge.From));
        }

        foreach(var edge in uses)
        {
            below.Add(NewRoute(edge.To));
        }

        var topRouter = new SideRouter(_grid, -1, chosenRow, chosen.Middle);
        var bottomRouter = new SideRouter(_grid, 1, chosenRow, chosen.Middle);
        var topLow = chosen.X + 12 + (CountOver(-1) * UsesPin);
        var topHigh = chosen.Right - 12 - (CountOver(1) * UsesPin);
        var upper = topRouter.Fan(above, topLow, topHigh, UsesPin);
        var lower = bottomRouter.Fan(below, chosen.X + 12, chosen.Right - 12, MayUsePort);

        KeepRoomOverRow(chosenRow);
        var growth = SideRouter.AssignTracks(_grid, upper);

        foreach(var entry in SideRouter.AssignTracks(_grid, lower))
        {
            growth[entry.Key] = Math.Max(growth.GetValueOrDefault(entry.Key), entry.Value);
        }

        if(chosenRow > 0)
            growth[chosenRow - 1] = Math.Max(growth.GetValueOrDefault(chosenRow - 1), RoomOverRow() + 20 - RowGap);

        MoveRowsDown(growth);
        SideRouter.PlaceTracks(_grid, upper);
        SideRouter.PlaceTracks(_grid, lower);
        foreach(var route in upper)
        {
            AddPlain(route, DiagramLineKind.Incoming, new StructureDirection(route.Far, _chosen));
        }

        foreach(var route in lower)
        {
            AddPlain(route, DiagramLineKind.Outgoing, new StructureDirection(_chosen, route.Far));
        }

        AddSameRowLines();
        foreach(var row in _grid.Rows)
        {
            foreach(var name in row)
            {
                CopyBox(name);
            }
        }
    }

    // The highest line over the row stands this far above it: 16 for the first, 10 more for each one above it.
    private double RoomOverRow()
    {
        var levels = Math.Max(CountOver(-1), CountOver(1));

        return levels == 0 ? 0 : BracketStart + (BracketStep * (levels - 1));
    }

    // The tracks of the lines coming down to the chosen module keep clear of the lines over its row.
    private void KeepRoomOverRow(int chosenRow)
    {
        if(RoomOverRow() > 0)
            _grid.Reserve[chosenRow] = RoomOverRow() + 6;
    }

    private Route NewRoute(string far)
    {
        return new Route(far, _grid.RowOf[far], _grid.Slots[far].Middle);
    }

    // A gap that needs more than six tracks grows by what its tracks lack, and the rows below move down.
    private void MoveRowsDown(Dictionary<int, double> growth)
    {
        var added = 0.0;

        for(var i = 0; i < _grid.Rows.Count; i++)
        {
            _grid.RowTop[i] += added;
            foreach(var name in _grid.Rows[i])
            {
                _grid.Slots[name].Y = _grid.RowTop[i];
            }

            added += growth.GetValueOrDefault(i);
        }

        Height += added;
    }

    private void CopyBox(string name)
    {
        var slot = _grid.Slots[name];

        _boxes[name] = new ModuleBox
        {
            Name = name,
            Row = _grid.RowOf[name],
            X = slot.X,
            Y = slot.Y,
            Width = slot.Width
        };
    }

    private void AddPlain(Route route, DiagramLineKind kind, StructureDirection direction)
    {
        var way = SideRouter.Way(_grid, route);
        var tip = new DiagramPoint(way.End.X, way.End.Y + ArrowGap);

        _lines.Add(new DiagramLine
        {
            Direction = direction,
            Kind = kind,
            Points = way.Points,
            Arrow = new DiagramArrow(tip, ArrowPointing.Down)
        });
    }

    // Neighbours are joined by straight lines between their facing edges, a second one when each may use the other. Modules
    // with others between them are joined by lines over the row: up from the user's top edge, along, and down into the
    // used module's top edge. The nearest partner's line is the lowest and leaves the chosen module at its outer corner,
    // so lines over the same stretch nest and never cross.
    private void AddSameRowLines()
    {
        var plans = new List<SameRowLinePlan>();

        PlanOverRow(-1, plans);
        PlanOverRow(1, plans);
        PlanStraightLines(plans);

        foreach(var plan in plans)
        {
            if(plan.Over != null)
            {
                AddOverRow(plan.Over, plan.Over.Port);
            }
            else
            {
                AddStraight(plan.Use, plan.Index, plan.Count);
            }
        }
    }

    private void PlanOverRow(int side, List<SameRowLinePlan> plans)
    {
        var over = Over(side);
        var ports = new Dictionary<string, int>(StringComparer.Ordinal);

        for(var i = 0; i < over.Count; i++)
        {
            var use = over[i];
            var partnerPort = ports.GetValueOrDefault(use.Partner);

            plans.Add(new SameRowLinePlan
            {
                Use = use,
                Over = new Bracket(use, i, partnerPort)
            });
            ports[use.Partner] = partnerPort + 1;
        }
    }

    private void PlanStraightLines(List<SameRowLinePlan> plans)
    {
        var byPartner = new Dictionary<string, List<SameRowUse>>(StringComparer.Ordinal);
        var groups = new List<List<SameRowUse>>();

        foreach(var use in _sameRow)
        {
            if(use.Distance != 1)
                continue;

            if(!byPartner.TryGetValue(use.Partner, out var group))
            {
                group = new List<SameRowUse>();
                byPartner.Add(use.Partner, group);
                groups.Add(group);
            }

            group.Add(use);
        }

        foreach(var group in groups)
        {
            for(var i = 0; i < group.Count; i++)
            {
                plans.Add(new SameRowLinePlan
                {
                    Use = group[i],
                    Index = i,
                    Count = group.Count
                });
            }
        }
    }

    // Between neighbours, at mid-height; two lines stand 12 apart.
    private void AddStraight(SameRowUse use, int index, int count)
    {
        var chosen = _grid.Slots[_chosen];
        var partner = _grid.Slots[use.Partner];
        var userIsChosen = string.CompareOrdinal(use.Direction.From, _chosen) == 0;
        var from = userIsChosen ? chosen : partner;
        var to = userIsChosen ? partner : chosen;
        var toRight = to.Middle > from.Middle;
        var y = chosen.Y + (count == 1 ? BoxHeight / 2 : 12 + (12 * index));
        var points = new List<DiagramPoint>
        {
            new DiagramPoint(toRight ? from.Right : from.X, y), new DiagramPoint(toRight ? to.X - ArrowGap : to.Right + ArrowGap, y)
        };
        var arrow = new DiagramArrow(new DiagramPoint(toRight ? to.X : to.Right, y), toRight ? ArrowPointing.Right : ArrowPointing.Left);

        _lines.Add(new DiagramLine
        {
            Direction = use.Direction,
            Kind = use.Kind,
            Points = points,
            Arrow = arrow,
            Radius = 12
        });
    }

    private void AddOverRow(Bracket line, int level)
    {
        var use = line.Use;
        var chosen = _grid.Slots[_chosen];
        var partner = _grid.Slots[use.Partner];
        var toRight = use.Side > 0;
        var chosenX = toRight ? chosen.Right - 10 - (line.Port * UsesPin) : chosen.X + 10 + (line.Port * UsesPin);
        var partnerX = toRight ? partner.X + 10 + (line.PartnerPort * UsesPin) : partner.Right - 10 - (line.PartnerPort * UsesPin);

        var userIsChosen = string.CompareOrdinal(use.Direction.From, _chosen) == 0;
        var fromX = userIsChosen ? chosenX : partnerX;
        var toX = userIsChosen ? partnerX : chosenX;
        var over = chosen.Y - BracketStart - (BracketStep * level);
        var points = new List<DiagramPoint>
        {
            new DiagramPoint(fromX, chosen.Y), new DiagramPoint(fromX, over), new DiagramPoint(toX, over), new DiagramPoint(toX, chosen.Y - ArrowGap)
        };
        var arrow = new DiagramArrow(new DiagramPoint(toX, chosen.Y), ArrowPointing.Down);

        _lines.Add(new DiagramLine
        {
            Direction = use.Direction,
            Kind = use.Kind,
            Points = points,
            Arrow = arrow,
            Radius = 12
        });
    }

    // The canvas holds every module, line and arrow: it grows to the right and downwards, and everything moves right
    // or down when a module or a line stands left of or above the first module.
    private void IncludeEverything()
    {
        var reach = new List<DiagramPoint>();

        foreach(var box in _boxes.Values)
        {
            reach.Add(new DiagramPoint(box.X, box.Y));
            reach.Add(new DiagramPoint(box.Right, box.Bottom));
        }

        foreach(var line in _lines)
        {
            foreach(var point in line.Points)
            {
                reach.Add(new DiagramPoint(point.X - 4, point.Y - 4));
                reach.Add(new DiagramPoint(point.X + 4, point.Y + 4));
            }

            reach.Add(new DiagramPoint(line.Arrow.Tip.X - 6, line.Arrow.Tip.Y - 10));
            reach.Add(new DiagramPoint(line.Arrow.Tip.X + 6, line.Arrow.Tip.Y + 10));
        }

        var bounds = DiagramBounds.Enclose(reach);
        var shift = Math.Max(0, -bounds.Left);
        var down = Math.Max(0, -bounds.Top);

        Width = Math.Max(_canvasWidth, bounds.Right) + shift;
        Height = Math.Max(Height, bounds.Bottom) + down;
        if(shift == 0 && down == 0)
            return;

        foreach(var name in new List<string>(_boxes.Keys))
        {
            _boxes[name] = _boxes[name] with { X = _boxes[name].X + shift, Y = _boxes[name].Y + down };
        }

        for(var i = 0; i < _lines.Count; i++)
        {
            _lines[i] = Moved(_lines[i], shift, down);
        }
    }

    private static DiagramLine Moved(DiagramLine line, double dx, double dy)
    {
        var points = new List<DiagramPoint>(line.Points.Count);

        foreach(var point in line.Points)
        {
            points.Add(new DiagramPoint(point.X + dx, point.Y + dy));
        }

        return line with
        {
            Points = points,
            Arrow = line.Arrow with { Tip = new DiagramPoint(line.Arrow.Tip.X + dx, line.Arrow.Tip.Y + dy) }
        };
    }
}