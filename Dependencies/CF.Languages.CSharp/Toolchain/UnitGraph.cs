using System;
using System.Collections.Generic;
using System.IO;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The units of the tree and how they depend on each other.
/// </summary>
/// <remarks>
/// A unit depends on the units of the projects it references: for the same framework when the referenced project has
/// it, otherwise on all of that project's frameworks, which asks for more and never for less.
/// </remarks>
internal sealed class UnitGraph
{
    private readonly Dictionary<string, ProjectEvaluation> _byPath = new Dictionary<string, ProjectEvaluation>(ToolchainPaths.Comparer);
    private readonly Dictionary<string, List<ProjectUnit>> _prerequisites = new Dictionary<string, List<ProjectUnit>>(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ProjectUnit>> _dependents = new Dictionary<string, List<ProjectUnit>>(StringComparer.Ordinal);

    public UnitGraph(IReadOnlyList<ProjectEvaluation> evaluations)
    {
        Evaluations = evaluations;
        var units = new List<ProjectUnit>();

        foreach(var evaluation in evaluations)
        {
            _byPath.Add(evaluation.Project.Path, evaluation);
            units.AddRange(evaluation.Units);
        }

        Units = units;
        foreach(var unit in Units)
        {
            _dependents[unit.Key] = new List<ProjectUnit>();
        }

        foreach(var unit in Units)
        {
            LinkPrerequisites(unit);
        }
    }

    public IReadOnlyList<ProjectUnit> Units { get; }

    public IReadOnlyList<ProjectEvaluation> Evaluations { get; }

    public IReadOnlyList<ProjectUnit> UnitsOf(string projectPath)
    {
        return _byPath.TryGetValue(projectPath, out var evaluation) ? evaluation.Units : new List<ProjectUnit>();
    }

    /// <summary>
    /// The names of the assemblies the projects of the tree are compiled into, taken from the compiler's output file
    /// each project says it writes.
    /// </summary>
    public IReadOnlyList<string> AssemblyNames()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var names = new List<string>();

        foreach(var unit in Units)
        {
            if(unit.IntermediateAssembly.Length == 0)
                continue;

            var name = Path.GetFileNameWithoutExtension(unit.IntermediateAssembly);

            if(seen.Add(name))
                names.Add(name);
        }

        return names;
    }

    public IReadOnlyList<ProjectUnit> PrerequisitesOf(ProjectUnit unit)
    {
        return _prerequisites[unit.Key];
    }

    public IReadOnlyList<ProjectUnit> DependentsOf(ProjectUnit unit)
    {
        return _dependents[unit.Key];
    }

    /// <summary>
    /// The projects this unit references that are in the tree but could not be evaluated: nothing can be said about
    /// them.
    /// </summary>
    public IReadOnlyList<ProjectEvaluation> UnreadablePrerequisitesOf(ProjectUnit unit)
    {
        var unreadable = new List<ProjectEvaluation>();

        foreach(var path in unit.ReferencedProjects)
        {
            if(_byPath.TryGetValue(path, out var evaluation) && evaluation.Failure != null)
                unreadable.Add(evaluation);
        }

        return unreadable;
    }

    /// <summary>
    /// The project files a project references, for any of its frameworks.
    /// </summary>
    public IReadOnlyList<string> ReferencedProjectsOf(string projectPath)
    {
        var seen = new HashSet<string>(ToolchainPaths.Comparer);
        var references = new List<string>();

        foreach(var unit in UnitsOf(projectPath))
        {
            foreach(var path in unit.ReferencedProjects)
            {
                if(seen.Add(path))
                    references.Add(path);
            }
        }

        return references;
    }

    private void LinkPrerequisites(ProjectUnit unit)
    {
        var prerequisites = new List<ProjectUnit>();

        foreach(var path in unit.ReferencedProjects)
        {
            foreach(var prerequisite in PickUnits(UnitsOf(path), unit.Framework))
            {
                prerequisites.Add(prerequisite);
                _dependents[prerequisite.Key].Add(unit);
            }
        }

        _prerequisites[unit.Key] = prerequisites;
    }

    private static IReadOnlyList<ProjectUnit> PickUnits(IReadOnlyList<ProjectUnit> candidates, string framework)
    {
        var same = new List<ProjectUnit>();

        foreach(var candidate in candidates)
        {
            if(string.CompareOrdinal(candidate.Framework, framework) == 0)
                same.Add(candidate);
        }

        return same.Count > 0 ? same : candidates;
    }
}