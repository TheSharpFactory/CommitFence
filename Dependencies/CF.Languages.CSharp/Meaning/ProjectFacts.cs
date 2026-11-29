using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CF.Core.Code;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// Indexes evaluated MSBuild project facts by project file path and keeps them for the lifetime of the answers they belong to.
/// </summary>
internal sealed class ProjectFacts
{
    private static readonly ConditionalWeakTable<MeaningAnswers, ProjectFacts> _answers = new ConditionalWeakTable<MeaningAnswers, ProjectFacts>();

    [ThreadStatic]
    private static string _lastTreeFolder;

    [ThreadStatic]
    private static Dictionary<string, ProjectFact> _lastEvaluated;

    private readonly Dictionary<string, ProjectFact> _files = new Dictionary<string, ProjectFact>(ToolchainPaths.Comparer);

    /// <summary>Creates an index from the given evaluated project facts.</summary>
    public ProjectFacts(IEnumerable<ProjectFact> facts)
    {
        foreach(var fact in facts)
        {
            _files[fact.File] = fact;
        }
    }

    /// <summary>Records evaluated project facts for the current tree on this thread.</summary>
    public static void RecordEvaluated(string treeFolder, IEnumerable<ProjectFact> facts)
    {
        var normalized = ToolchainPaths.Normalize(treeFolder);

        if(_lastEvaluated == null || _lastTreeFolder == null || !string.Equals(_lastTreeFolder, normalized, ToolchainPaths.Comparison))
        {
            _lastTreeFolder = normalized;
            _lastEvaluated = new Dictionary<string, ProjectFact>(ToolchainPaths.Comparer);
        }

        foreach(var fact in facts)
        {
            _lastEvaluated[fact.File] = fact;
        }
    }

    /// <summary>Captures the evaluated project facts matching the compiled units on this thread, if any.</summary>
    public static ProjectFacts CaptureFor(IReadOnlyList<UnitFacts> units)
    {
        if(_lastEvaluated == null || _lastEvaluated.Count == 0)
            return null;

        var captured = new List<ProjectFact>();
        var seen = new HashSet<string>(ToolchainPaths.Comparer);

        foreach(var unit in units)
        {
            var partKey = unit.PartKey.AsSpan();
            var separator = partKey.LastIndexOf('|');

            if(separator <= 0)
                continue;

            var projectFile = partKey.Slice(0, separator).ToString();

            if(!seen.Add(projectFile))
                continue;

            if(_lastEvaluated.TryGetValue(projectFile, out var fact))
                captured.Add(fact);
        }

        return captured.Count == 0 ? null : new ProjectFacts(captured);
    }

    /// <summary>Attaches the project index to its C# build answers.</summary>
    public static void Keep(MeaningAnswers answers, ProjectFacts facts)
    {
        _answers.AddOrUpdate(answers, facts);
    }

    /// <summary>Gets the project index for this set of build answers, if it has one.</summary>
    public static ProjectFacts For(MeaningAnswers answers)
    {
        return _answers.TryGetValue(answers, out var facts) ? facts : null;
    }

    /// <summary>Finds the evaluated project fact for the relative project path, or null when absent.</summary>
    public ProjectFact Find(string file)
    {
        return _files.TryGetValue(file, out var fact) ? fact : null;
    }
}