using System;
using System.Collections.Generic;
using CF.Core.Collections;
using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>Orders modules by the longest chain below them. Mutually reachable modules share a layer.</summary>
internal sealed class ModuleLayers
{
    public ModuleLayers(StructureReport report)
    {
        var edges = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach(var edge in report.AllowedDirections)
        {
            AddLink(edges, edge.From, edge.To);
        }

        var reachable = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach(var module in report.Modules)
        {
            reachable.Add(module.Name, Reach(module.Name, edges));
        }

        var groups = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach(var module in report.Modules)
        {
            groups.Add(module.Name, GroupOf(module.Name, reachable));
        }

        var lower = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach(var edge in report.AllowedDirections)
        {
            var from = groups[edge.From];
            var to = groups[edge.To];

            if(string.CompareOrdinal(from, to) != 0)
                AddLink(lower, from, to);
        }

        var heights = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach(var group in groups.Values)
        {
            Height(group, lower, heights);
        }

        var levels = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach(var module in report.Modules)
        {
            levels.Add(module.Name, heights[groups[module.Name]]);
        }

        Level = levels;
        Cycles = FindCycles(groups);

        var rows = MakeRows(levels);
        var linked = FindNeighbours(report.AllowedDirections, levels);

        OrderRows(rows, linked);
        Rows = rows;

        var order = new List<string>();

        foreach(var row in rows)
        {
            order.AddRange(row);
        }

        Order = order;
    }

    public IReadOnlyList<IReadOnlyList<string>> Rows { get; }

    public IReadOnlyList<string> Order { get; }

    public IReadOnlyDictionary<string, int> Level { get; }

    /// <summary>The groups of modules that may use each other, directly or through others. Each group shares a layer.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Cycles { get; }

    private static void AddLink(Dictionary<string, List<string>> links, string from, string to)
    {
        if(!links.TryGetValue(from, out var names))
        {
            names = new List<string>();
            links.Add(from, names);
        }

        names.Add(to);
    }

    private static HashSet<string> Reach(string start, Dictionary<string, List<string>> edges)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { start };
        var queue = new Queue<string>();

        queue.Enqueue(start);

        while(queue.TryDequeue(out var name))
        {
            if(!edges.TryGetValue(name, out var targets))
                continue;

            foreach(var next in targets)
            {
                if(seen.Add(next))
                    queue.Enqueue(next);
            }
        }

        return seen;
    }

    private static string GroupOf(string name, Dictionary<string, HashSet<string>> reachable)
    {
        var group = name;

        foreach(var other in reachable[name])
        {
            if(reachable[other].Contains(name) && string.CompareOrdinal(other, group) < 0)
                group = other;
        }

        return group;
    }

    private static int Height(string group, Dictionary<string, List<string>> lower, Dictionary<string, int> heights)
    {
        if(heights.TryGetValue(group, out var height))
            return height;

        if(lower.TryGetValue(group, out var next))
        {
            foreach(var target in next)
            {
                height = Math.Max(height, Height(target, lower, heights) + 1);
            }
        }

        heights.Add(group, height);

        return height;
    }

    private static List<IReadOnlyList<string>> FindCycles(Dictionary<string, string> groups)
    {
        var members = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach(var entry in groups)
        {
            AddLink(members, entry.Value, entry.Key);
        }

        var cycles = new List<IReadOnlyList<string>>();

        foreach(var cycle in members.Values)
        {
            if(cycle.Count < 2)
                continue;

            StableSort.Sort(cycle, string.CompareOrdinal);
            cycles.Add(cycle);
        }

        StableSort.Sort(cycles, CompareCycles);

        return cycles;
    }

    private static int CompareCycles(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        return string.CompareOrdinal(left[0], right[0]);
    }

    private static List<List<string>> MakeRows(Dictionary<string, int> levels)
    {
        var byLevel = new Dictionary<int, List<string>>();

        foreach(var entry in levels)
        {
            if(!byLevel.TryGetValue(entry.Value, out var row))
            {
                row = new List<string>();
                byLevel.Add(entry.Value, row);
            }

            row.Add(entry.Key);
        }

        var orderedLevels = new List<int>(byLevel.Keys);
        var rows = new List<List<string>>(orderedLevels.Count);

        StableSort.Sort(orderedLevels, CompareLevels);

        foreach(var level in orderedLevels)
        {
            var row = byLevel[level];

            StableSort.Sort(row, string.CompareOrdinal);
            rows.Add(row);
        }

        return rows;
    }

    private static int CompareLevels(int left, int right)
    {
        return right.CompareTo(left);
    }

    private static Dictionary<string, List<string>> FindNeighbours(IReadOnlyList<StructureDirection> directions, Dictionary<string, int> levels)
    {
        var links = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach(var edge in directions)
        {
            if(string.CompareOrdinal(edge.From, edge.To) == 0 || !levels.ContainsKey(edge.From) || !levels.ContainsKey(edge.To))
                continue;

            AddLink(links, edge.From, edge.To);
            AddLink(links, edge.To, edge.From);
        }

        return links;
    }

    /// <summary>
    /// Four sweeps (down, up, down, up) sort each row by the mean place of the modules each one is linked to, in either
    /// direction. A module linked to none keeps its own place, and equal keys keep their order, so the result does not
    /// depend on which module is chosen.
    /// </summary>
    private static void OrderRows(List<List<string>> rows, Dictionary<string, List<string>> linked)
    {
        var place = new Dictionary<string, double>(StringComparer.Ordinal);

        foreach(var row in rows)
        {
            SavePlaces(row, place);
        }

        for(var i = 0; i < 4; i++)
        {
            for(var j = 0; j < rows.Count; j++)
            {
                var index = i % 2 == 0 ? j : rows.Count - 1 - j;
                var row = rows[index];
                var places = new List<ModulePlace>(row.Count);

                foreach(var name in row)
                {
                    places.Add(new ModulePlace(name, KeyOf(name, linked, place), place[name]));
                }

                StableSort.Sort(places, ComparePlaces);
                row.Clear();

                foreach(var module in places)
                {
                    row.Add(module.Name);
                }

                SavePlaces(row, place);
            }
        }
    }

    private static int ComparePlaces(ModulePlace left, ModulePlace right)
    {
        var byMean = left.Mean.CompareTo(right.Mean);

        return byMean == 0 ? left.Previous.CompareTo(right.Previous) : byMean;
    }

    private static double KeyOf(string name, Dictionary<string, List<string>> linked, Dictionary<string, double> place)
    {
        if(!linked.TryGetValue(name, out var neighbours))
            return place[name];

        var sum = 0d;

        foreach(var other in neighbours)
        {
            sum += place[other];
        }

        return sum / neighbours.Count;
    }

    private static void SavePlaces(List<string> row, Dictionary<string, double> place)
    {
        for(var i = 0; i < row.Count; i++)
        {
            place[row[i]] = (i + 0.5) / row.Count;
        }
    }
}