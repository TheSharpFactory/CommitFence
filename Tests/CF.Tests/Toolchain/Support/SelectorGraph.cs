using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Changes;
using CF.Languages.CSharp.Toolchain;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// A graph of units held in memory, as the evaluation of a tree would give it, for the questions that need no build.
/// </summary>
/// <remarks>
/// Library (net9.0) is needed by Consumer (net9.0 and net11.0), which is needed by Tool (net11.0). Other (net11.0) stands
/// alone and shares Shared/Common.cs with Library.
/// </remarks>
internal sealed class SelectorGraph
{
    private static readonly string[] _librarySources = new string[] { "Library/Greeter.cs", "Shared/Common.cs" };
    private static readonly string[] _consumerSources = new string[] { "Consumer/Use.cs" };
    private static readonly string[] _toolSources = new string[] { "Tool/Runner.cs" };
    private static readonly string[] _otherSources = new string[] { "Other/Lonely.cs", "Shared/Common.cs" };
    private static readonly string[] _libraryReference = new string[] { "Library" };
    private static readonly string[] _consumerReference = new string[] { "Consumer" };
    private static readonly string[] _projectNames = new string[] { "Library", "Consumer", "Tool", "Other" };

    public SelectorGraph(string treeFolder)
    {
        Tree = ToolchainPaths.Normalize(treeFolder);
        Graph = new UnitGraph(new List<ProjectEvaluation>
        {
            Evaluate("Library", Unit("Library", "net9.0", _librarySources, Array.Empty<string>())),
            Evaluate("Consumer", Unit("Consumer", "net9.0", _consumerSources, _libraryReference), Unit("Consumer", "net11.0", _consumerSources, _libraryReference)),
            Evaluate("Tool", Unit("Tool", "net11.0", _toolSources, _consumerReference)),
            Evaluate("Other", Unit("Other", "net11.0", _otherSources, Array.Empty<string>()))
        });

        var folders = new List<string>(_projectNames.Length);

        foreach(var name in _projectNames)
        {
            folders.Add(ToolchainPaths.Combine(Tree, name));
        }

        ProjectFolders = folders;
    }

    public string Tree { get; }

    public UnitGraph Graph { get; }

    public IReadOnlyList<string> ProjectFolders { get; }

    public static ChangedFile Change(string text)
    {
        var kind = text.AsSpan(0, 2);
        var path = text.AsSpan().Slice(2);
        var arrow = path.IndexOf("->", StringComparison.Ordinal);

        if(arrow >= 0)
        {
            return new ChangedFile
            {
                Path = path.Slice(arrow + 2).ToString(),
                Status = ChangeStatus.Renamed,
                ChangedLines = new List<LineRange>(),
                PreviousPath = path.Slice(0, arrow).ToString()
            };
        }

        return new ChangedFile
        {
            Path = path.ToString(),
            Language = path.EndsWith(".cs", StringComparison.Ordinal) ? "csharp" : null,
            Status = kind.SequenceEqual("D:") ? ChangeStatus.Deleted : ChangeStatus.Modified,
            ChangedLines = new List<LineRange>()
        };
    }

    public BuildPlan Select(bool isWholeReview, IEnumerable<string> changes)
    {
        var files = new List<ChangedFile>();

        foreach(var change in changes)
        {
            files.Add(Change(change));
        }

        return isWholeReview ? ChangeSelector.SelectForWholeReview(Graph, Tree, files) : ChangeSelector.SelectForChange(Graph, Tree, files);
    }

    private ProjectEvaluation Evaluate(string name, params ProjectUnit[] units)
    {
        return ProjectEvaluation.Succeeded(new ProjectFile(ToolchainPaths.Combine(Tree, name + "/" + name + ".csproj"), name), units.ToList());
    }

    private ProjectUnit Unit(string project, string framework, string[] sources, string[] references)
    {
        var file = new ProjectFile(ToolchainPaths.Combine(Tree, project + "/" + project + ".csproj"), project);
        var compiled = new HashSet<string>(StringComparer.Ordinal);
        var referenced = new List<string>(references.Length);

        foreach(var source in sources)
        {
            compiled.Add(ToolchainPaths.Combine(Tree, source));
        }

        foreach(var name in references)
        {
            referenced.Add(ToolchainPaths.Combine(Tree, name + "/" + name + ".csproj"));
        }

        return new ProjectUnit
        {
            Project = file,
            Framework = framework,
            CompileFiles = compiled.ToFrozenSet(StringComparer.Ordinal),
            ReferencedProjects = referenced,
            IntermediateAssembly = ToolchainPaths.Combine(Tree, project + "/obj/fake.dll"),
            DefineConstants = new List<string>(),
            RepositoryAfterTargets = string.Empty
        };
    }
}