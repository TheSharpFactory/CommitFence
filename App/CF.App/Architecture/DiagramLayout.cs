using System;
using System.Collections.Generic;
using CF.Core.Collections;
using CF.Core.Ports;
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
    private static double BreachRoom { get; } = 72;
    private static double WordWidth { get; } = 54;
    private static double WordHeight { get; } = 22;
    private static double BracketStart { get; } = 16;
    private static double BracketStep { get; } = 10;

    private readonly List<DiagramLine> _lines = new List<DiagramLine>();
    private readonly Dictionary<string, ModuleBox> _boxes = new Dictionary<string, ModuleBox>(StringComparer.Ordinal);
    private readonly string _chosen;
    private readonly StructureBreach _marked;
    private readonly StructureBreach _breach;
    private readonly RowGrid _grid;
    private readonly List<SameRowUse> _sameRow = new List<SameRowUse>();
    private BreachForm _form;
    private double _canvasWidth;
    private double _lane;

    /// <param name="parts">The modules, the chosen one, the directions, the breach and the width of the panel.</param>
    public DiagramLayout(DiagramLayoutParts parts)
    {
        _chosen = parts.Chosen;
        _marked = parts.Breach;
        _grid = new RowGrid(parts.Layers.Rows);
        if(!parts.Layers.Level.ContainsKey(parts.Chosen))
            return;

        _breach = IsChosenBreach(parts.Breach, parts.Layers) ? parts.Breach : null;

        var chosenRow = _grid.RowOf[_chosen];
        var users = DirectionsAcrossRows(parts.Directions, chosenRow, true);
        var uses = DirectionsAcrossRows(parts.Directions, chosenRow, false);

        ChooseForm();
        _sameRow.AddRange(FindSameRowUses(parts.Directions));
        PlaceRows(parts.Viewport, users.Count, uses.Count);
        RouteLines(users, uses);
        IncludeEverything();
    }

    private bool IsChosenBreach(StructureBreach breach, ModuleLayers layers)
    {
        if(breach == null || string.CompareOrdinal(breach.FromModule, breach.ToModule) == 0)
            return false;

        if(string.CompareOrdinal(breach.FromModule, _chosen) != 0 && string.CompareOrdinal(breach.ToModule, _chosen) != 0)
            return false;

        return layers.Level.ContainsKey(breach.FromModule) && layers.Level.ContainsKey(breach.ToModule);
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

    private string Far
    {
        get { return string.CompareOrdinal(_breach.FromModule, _chosen) == 0 ? _breach.ToModule : _breach.FromModule; }
    }

    // The red line takes the first form that fits. The loop: its two modules are in different rows and each ends its row.
    // Otherwise it is one more line of the side its other module is on, or a line in the row they share.
    private void ChooseForm()
    {
        if(_breach == null)
            return;

        var from = _grid.RowOf[_breach.FromModule];
        var to = _grid.RowOf[_breach.ToModule];
        var far = _grid.RowOf[Far];
        var chosen = _grid.RowOf[_chosen];

        _form = from != to && _grid.EndsItsRow(_breach.FromModule) && _grid.EndsItsRow(_breach.ToModule) ? BreachForm.Loop :
            far < chosen ? BreachForm.Above : far > chosen ? BreachForm.Below : BreachForm.SameRow;
    }

    // Every line in the chosen module's row, the nearest partners first: the allowed directions to or from a module of the
    // row (modules that may use each other share a row) and, in the red line's row form, the use that breaks a direction.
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

        if(_form == BreachForm.SameRow)
            found.Add(UseOf(new StructureDirection(_breach.FromModule, _breach.ToModule), DiagramLineKind.Breach, Far, row));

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
        var markedFrom = _marked != null && string.CompareOrdinal(name, _marked.FromModule) == 0;

        // A name's width: Cascadia Mono sets 13 pixel text 7.62 wide a character; 7.7 leaves room for the faces that stand in for it.
        var width = (name.Length * 7.7) + 22 + (markedFrom ? 20 : 0);

        if(string.CompareOrdinal(name, _chosen) != 0)
            return RoomForEnds(name, width);

        var below = uses + (_form == BreachForm.Below ? 1 : 0);
        var above = users + (_form == BreachForm.Above ? 1 : 0) + CountOver(-1) + CountOver(1);

        return Math.Max(width + 2, Math.Max((below * MayUsePort) + 24, (above * UsesPin) + 24));
    }

    // A module at the far end of lines over the row keeps a port of its own for each.
    private double RoomForEnds(string name, double width)
    {
        var ends = Math.Max(CountOver(-1, name), CountOver(1, name));

        return Math.Max(width, (ends * UsesPin) + 20);
    }

    // Every layer is one row, never wrapped. A row of n modules is spread over the canvas: each module in the middle of its
    // own n-th when that leaves at least 32 between neighbours and both outer modules inside the canvas, otherwise evenly
    // spaced, at least 20 apart, filling the width. While a use breaks a direction, the right 72 are kept free for the red line's lane.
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

        var reserve = _marked == null ? 0 : BreachRoom;
        var room = Math.Max(viewport - reserve, need);

        _canvasWidth = Math.Max(viewport, need + reserve);
        var top = 0.0;

        foreach(var row in _grid.Rows)
        {
            var slots = SpreadRow(row, widths, room);

            for(var i = 0; i < row.Count; i++)
            {
                slots[i].Y = top;
                _grid.Slots[row[i]] = slots[i];
            }

            _grid.RowTop.Add(top);
            top += BoxHeight + RowGap;
        }

        Height = top - RowGap;
        if(_form == BreachForm.Loop)
            MakeLane();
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

    // The loop's lane is 48 right of the rightmost module of every row from one end to the other. Other lines keep out of
    // its way: in the rows between, right of the lane less 24; in the row of each end, right of that module.
    private void MakeLane()
    {
        var first = Math.Min(_grid.RowOf[_breach.FromModule], _grid.RowOf[_breach.ToModule]);
        var last = Math.Max(_grid.RowOf[_breach.FromModule], _grid.RowOf[_breach.ToModule]);

        var right = _grid.Last(first).Right;

        for(var row = first + 1; row <= last; row++)
        {
            right = Math.Max(right, _grid.Last(row).Right);
        }

        _lane = right + 48;
        _canvasWidth = Math.Max(_canvasWidth, _lane + 24);
        for(var row = first + 1; row < last; row++)
        {
            _grid.Blocked[row] = _lane - 24;
        }

        foreach(var name in new List<string> { _breach.FromModule, _breach.ToModule })
        {
            _grid.Blocked[_grid.RowOf[name]] = _grid.Slots[name].Right;
        }
    }

    private void RouteLines(List<StructureDirection> users, List<StructureDirection> uses)
    {
        var chosenRow = _grid.RowOf[_chosen];
        var chosen = _grid.Slots[_chosen];
        var above = new List<Route>(users.Count);
        var below = new List<Route>(uses.Count);

        foreach(var edge in users)
        {
            above.Add(NewRoute(RouteKind.Uses, edge.From));
        }

        foreach(var edge in uses)
        {
            below.Add(NewRoute(RouteKind.MayUse, edge.To));
        }

        if(_form == BreachForm.Above)
            above.Add(NewRoute(RouteKind.Breach, Far));

        if(_form == BreachForm.Below)
            below.Add(NewRoute(RouteKind.Breach, Far));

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
            if(route.Kind == RouteKind.Uses)
                AddPlain(route, DiagramLineKind.Incoming, new StructureDirection(route.Far, _chosen));
        }

        foreach(var route in lower)
        {
            if(route.Kind == RouteKind.MayUse)
                AddPlain(route, DiagramLineKind.Outgoing, new StructureDirection(_chosen, route.Far));
        }

        AddSideBreaches(upper, -1);
        AddSideBreaches(lower, 1);
        AddLoopForm();
        AddSameRowLines();
        foreach(var row in _grid.Rows)
        {
            foreach(var name in row)
            {
                CopyBox(name);
            }
        }
    }

    private void AddSideBreaches(List<Route> routes, int side)
    {
        foreach(var route in routes)
        {
            if(route.Kind == RouteKind.Breach)
                AddBreachInOrder(route, side);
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

    private Route NewRoute(RouteKind kind, string far)
    {
        return new Route(kind, far, _grid.RowOf[far], _grid.Slots[far].Middle);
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
        var way = SideRouter.Way(_grid, route, 0);
        var tip = new DiagramPoint(way.End.X, way.End.Y + ArrowGap);

        _lines.Add(new DiagramLine
        {
            Direction = direction,
            Kind = kind,
            Points = way.Points,
            Arrow = new DiagramArrow(tip, ArrowPointing.Down)
        });
    }

    // The red line in the order of its side. Its arrow points at the module that may not be used: at the far module, or at
    // the chosen one when that is the module used.
    private void AddBreachInOrder(Route route, int side)
    {
        var atFar = string.CompareOrdinal(_breach.ToModule, route.Far) == 0;
        var arrowAtStart = side < 0 ? atFar : !atFar;
        var way = SideRouter.Way(_grid, route, arrowAtStart ? 10 : 0);
        var direction = new StructureDirection(_breach.FromModule, _breach.ToModule);
        var arrow = arrowAtStart
            ? new DiagramArrow(new DiagramPoint(way.Start.X, way.Start.Y), ArrowPointing.Up)
            : new DiagramArrow(new DiagramPoint(way.End.X, way.End.Y + ArrowGap), ArrowPointing.Down);
        var fallback = side < 0
            ? new DiagramPoint(way.Start.X, way.Start.Y + (RowGap / 2))
            : new DiagramPoint(way.End.X, way.End.Y - (RowGap / 2) + 8);

        _lines.Add(new DiagramLine
        {
            Direction = direction,
            Kind = DiagramLineKind.Breach,
            Points = way.Points,
            Arrow = arrow,
            Radius = 8,
            Word = WordAt(way.Runs, fallback)
        });
    }

    private void AddLoopForm()
    {
        if(_breach == null)
            return;

        var from = _grid.Slots[_breach.FromModule];
        var to = _grid.Slots[_breach.ToModule];
        var direction = new StructureDirection(_breach.FromModule, _breach.ToModule);

        if(_form == BreachForm.Loop)
            AddLoop(direction, from, to);
    }

    // Out of the user's right edge at mid-height, right to the lane, along it, and left into the right edge of the module
    // it may not use. Nothing else uses the lane or the rows' right ends that it passes.
    private void AddLoop(StructureDirection direction, Slot from, Slot to)
    {
        var fromY = from.Y + (BoxHeight / 2);
        var toY = to.Y + (BoxHeight / 2);
        var points = new List<DiagramPoint>
        {
            new DiagramPoint(from.Right, fromY), new DiagramPoint(_lane, fromY), new DiagramPoint(_lane, toY), new DiagramPoint(to.Right + 10, toY)
        };
        var runs = new List<DiagramRun>();

        runs.Add(new DiagramRun(points[1], points[2]));
        _lines.Add(new DiagramLine
        {
            Direction = direction,
            Kind = DiagramLineKind.Breach,
            Points = points,
            Arrow = new DiagramArrow(new DiagramPoint(to.Right, toY), ArrowPointing.Left),
            Radius = 12,
            Word = WordAt(runs, null)
        });
    }

    // Neighbours are joined by straight lines between their facing edges, a second one when each may use the other. Modules
    // with others between them are joined by lines over the row: up from the user's top edge, along, and down into the
    // used module's top edge. The nearest partner's line is the lowest and leaves the chosen module at its outer corner,
    // so lines over the same stretch nest and never cross. The red line is drawn last, so that its word finds a free place.
    private void AddSameRowLines()
    {
        var plans = new List<SameRowLinePlan>();

        PlanOverRow(-1, plans);
        PlanOverRow(1, plans);
        PlanStraightLines(plans);
        StableSort.Sort(plans, CompareBreachLast);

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

    private static int CompareBreachLast(SameRowLinePlan left, SameRowLinePlan right)
    {
        return (left.Use.Kind == DiagramLineKind.Breach).CompareTo(right.Use.Kind == DiagramLineKind.Breach);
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
        var breach = use.Kind == DiagramLineKind.Breach;
        var gap = breach ? 10 : ArrowGap;
        var points = new List<DiagramPoint>
        {
            new DiagramPoint(toRight ? from.Right : from.X, y), new DiagramPoint(toRight ? to.X - gap : to.Right + gap, y)
        };
        var arrow = new DiagramArrow(new DiagramPoint(toRight ? to.X : to.Right, y), toRight ? ArrowPointing.Right : ArrowPointing.Left);
        var fallback = new DiagramPoint(points[1].X, chosen.Y - (RowGap / 2));

        _lines.Add(new DiagramLine
        {
            Direction = use.Direction,
            Kind = use.Kind,
            Points = points,
            Arrow = arrow,
            Radius = 12,
            Word = breach ? WordAt(SideRouter.RunsOf(points), fallback) : null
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
        var breach = use.Kind == DiagramLineKind.Breach;
        var gap = breach ? 10 : ArrowGap;
        var points = new List<DiagramPoint>
        {
            new DiagramPoint(fromX, chosen.Y), new DiagramPoint(fromX, over), new DiagramPoint(toX, over), new DiagramPoint(toX, chosen.Y - gap)
        };
        var arrow = new DiagramArrow(new DiagramPoint(toX, chosen.Y), ArrowPointing.Down);
        var fallback = new DiagramPoint(toX, chosen.Y - (RowGap / 2));

        _lines.Add(new DiagramLine
        {
            Direction = use.Direction,
            Kind = use.Kind,
            Points = points,
            Arrow = arrow,
            Radius = 12,
            Word = breach ? WordAt(SideRouter.RunsOf(points), fallback, true) : null
        });
    }

    // The word stands on the line's longest upright part when that is at least 40 long; otherwise on its longest sideways
    // part when that is at least 64 long (for a line over the row, at the place nearest the middle that no other line
    // runs under); otherwise 37 right of the line's far end.
    private DiagramPoint WordAt(List<DiagramRun> runs, DiagramPoint? fallback, bool keepClear = false)
    {
        var upright = LongestUpright(runs);
        var sideways = LongestSideways(runs);

        if(upright != null && Math.Abs(upright.To.Y - upright.From.Y) >= 40)
            return new DiagramPoint(upright.From.X, (upright.From.Y + upright.To.Y) / 2);

        if(sideways != null && Math.Abs(sideways.To.X - sideways.From.X) >= 64)
        {
            var middle = new DiagramPoint((sideways.From.X + sideways.To.X) / 2, sideways.From.Y);

            if(!keepClear)
                return middle;

            var place = ClearPlaceOnRun(sideways.From, sideways.To);

            if(place.HasValue)
                return place.Value;
        }

        var far = fallback.HasValue ? fallback.Value : new DiagramPoint(0, 0);

        return new DiagramPoint(far.X + 37, far.Y);
    }

    // The longest upright run, the first of them when several are as long; null when the line has none.
    private static DiagramRun LongestUpright(List<DiagramRun> runs)
    {
        var longest = (DiagramRun)null;

        foreach(var run in runs)
        {
            if(Math.Abs(run.From.X - run.To.X) >= .5)
                continue;

            if(longest == null || Math.Abs(run.To.Y - run.From.Y) > Math.Abs(longest.To.Y - longest.From.Y))
                longest = run;
        }

        return longest;
    }

    // The longest sideways run, the first of them when several are as long; null when the line has none.
    private static DiagramRun LongestSideways(List<DiagramRun> runs)
    {
        var longest = (DiagramRun)null;

        foreach(var run in runs)
        {
            if(Math.Abs(run.From.X - run.To.X) < .5)
                continue;

            if(longest == null || Math.Abs(run.To.X - run.From.X) > Math.Abs(longest.To.X - longest.From.X))
                longest = run;
        }

        return longest;
    }

    // Along a sideways run, the place nearest its middle where the word's shape touches no line drawn so far.
    private DiagramPoint? ClearPlaceOnRun(DiagramPoint from, DiagramPoint to)
    {
        var low = Math.Min(from.X, to.X) + (WordWidth / 2) + 6;
        var high = Math.Max(from.X, to.X) - (WordWidth / 2) - 6;
        var middle = (from.X + to.X) / 2;

        for(var i = 0; middle - i >= low || middle + i <= high; i += 8)
        {
            foreach(var x in new List<double> { middle - i, middle + i })
            {
                if(x >= low && x <= high && !TouchesALine(new DiagramPoint(x, from.Y)))
                    return new DiagramPoint(x, from.Y);
            }
        }

        return null;
    }

    private bool TouchesALine(DiagramPoint centre)
    {
        var halfWidth = (WordWidth / 2) + 6;
        var halfHeight = (WordHeight / 2) + 4;

        foreach(var line in _lines)
        {
            foreach(var run in SideRouter.RunsOf(line.Points))
            {
                var overlapsWidth = Math.Max(run.From.X, run.To.X) >= centre.X - halfWidth && Math.Min(run.From.X, run.To.X) <= centre.X + halfWidth;
                var overlapsHeight = Math.Max(run.From.Y, run.To.Y) >= centre.Y - halfHeight && Math.Min(run.From.Y, run.To.Y) <= centre.Y + halfHeight;

                if(overlapsWidth && overlapsHeight)
                    return true;
            }
        }

        return false;
    }

    // The canvas holds every module, line, arrow and word: it grows to the right and downwards, and everything moves right
    // or down when a module, a line or a word stands left of or above the first module.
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
            if(line.Word.HasValue)
            {
                var word = line.Word.Value;

                reach.Add(new DiagramPoint(word.X - (WordWidth / 2) - 3, word.Y - (WordHeight / 2) - 3));
                reach.Add(new DiagramPoint(word.X + (WordWidth / 2) + 3, word.Y + (WordHeight / 2) + 3));
            }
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
            Arrow = line.Arrow with { Tip = new DiagramPoint(line.Arrow.Tip.X + dx, line.Arrow.Tip.Y + dy) },
            Word = line.Word.HasValue ? new DiagramPoint(line.Word.Value.X + dx, line.Word.Value.Y + dy) : null
        };
    }
}