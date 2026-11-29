using System;
using System.Collections.Generic;
using CF.Core.Collections;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Orders planned project units topologically so every prerequisite builds before its dependents, with ties broken
/// deterministically by unit label.
/// </summary>
internal sealed class BuildOrderBuilder
{
    private readonly UnitGraph _graph;
    private readonly HashSet<string> _memberKeys = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> _visited = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<ProjectUnit> _ordered = new List<ProjectUnit>();

    private BuildOrderBuilder(UnitGraph graph, IReadOnlyList<ProjectUnit> units)
    {
        _graph = graph;
        foreach(var unit in units)
        {
            _memberKeys.Add(unit.Key);
        }
    }

    public static List<ProjectUnit> Order(IReadOnlyList<ProjectUnit> units, UnitGraph graph)
    {
        var builder = new BuildOrderBuilder(graph, units);
        var sorted = new List<ProjectUnit>(units.Count);

        sorted.AddRange(units);
        StableSort.Sort(sorted, CompareByLabel);
        foreach(var unit in sorted)
        {
            builder.Visit(unit);
        }

        return builder._ordered;
    }

    private void Visit(ProjectUnit unit)
    {
        if(!_visited.Add(unit.Key))
            return;

        var prerequisites = new List<ProjectUnit>();

        foreach(var candidate in _graph.PrerequisitesOf(unit))
        {
            if(_memberKeys.Contains(candidate.Key))
                prerequisites.Add(candidate);
        }

        StableSort.Sort(prerequisites, CompareByLabel);
        foreach(var prerequisite in prerequisites)
        {
            Visit(prerequisite);
        }

        _ordered.Add(unit);
    }

    private static int CompareByLabel(ProjectUnit left, ProjectUnit right)
    {
        return string.CompareOrdinal(left.Label, right.Label);
    }
}