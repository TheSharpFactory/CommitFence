using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using CF.Core.Ports;
using CF.Tests.Wire;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// A stand-in for the dotnet command: it answers the questions the review asks about the tree from a description of the
/// projects, and plays the builds from a script, writing the compiler's log where the review asked for it.
/// </summary>
internal sealed class FakeDotnet : IProcessRunner
{
    private readonly string _tree;
    private readonly List<FakeProject> _projects;
    private readonly Lock _syncRoot = new Lock();
    private readonly List<ProcessRequest> _requests = new List<ProcessRequest>();

    public FakeDotnet(string tree, params FakeProject[] projects)
    {
        _tree = tree;
        _projects = projects.ToList();
    }

    /// <summary>
    /// The text between two symbols in DefineConstants; the compiler's task takes a semicolon, a comma or a space.
    /// </summary>
    public string SymbolSeparator { get; set; } = ";";

    public ProcessResult VersionAnswer { get; set; } = new ProcessResult(0, "11.0.100\n", string.Empty);

    /// <summary>
    /// What a restore answers for a project (its file name without extension); a restore succeeds by default.
    /// </summary>
    public Func<string, ProcessResult> RestoreAnswer { get; set; } = SuccessfulRestore;

    /// <summary>
    /// What a build answers; by default, and when the script answers null, a build succeeds with a log that holds only the closing entry of the analyzer.
    /// </summary>
    public Func<BuildCall, BuildAnswer> BuildAnswerFor { get; set; }

    /// <summary>
    /// Describes the project another way from now on: the same project file, other frameworks, sources or references.
    /// </summary>
    public void Replace(FakeProject project)
    {
        for(var i = _projects.Count - 1; i >= 0; i--)
        {
            if(string.CompareOrdinal(_projects[i].Path, project.Path) == 0)
                _projects.RemoveAt(i);
        }

        _projects.Add(project);
    }

    /// <summary>
    /// The lines the manifest of a build holds besides the sources, the references and the properties the fake writes
    /// itself, such as the files given to an analyzer; each is a tag, a bar and a value, as the real target writes them.
    /// </summary>
    public Func<BuildCall, IReadOnlyList<string>> ManifestAdditions { get; set; } = NoManifestAdditions;

    /// <summary>
    /// Whether the compiler of a build wrote its log to the path the review asked for.
    /// </summary>
    public Func<BuildCall, bool> LogIsAsked { get; set; } = Always;

    /// <summary>
    /// Whether the manifest of a build has its closing line: a manifest cut short does not.
    /// </summary>
    public Func<BuildCall, bool> ManifestIsClosed { get; set; } = Always;

    public IReadOnlyList<ProcessRequest> Requests
    {
        get
        {
            lock(_syncRoot)
                return _requests.ToList();
        }
    }

    public List<BuildCall> Builds { get; } = new List<BuildCall>();

    public ProcessResult Run(ProcessRequest request)
    {
        lock(_syncRoot)
            _requests.Add(request);

        var arguments = request.Arguments;

        if(arguments.Count > 0 && string.CompareOrdinal(arguments[0], "--version") == 0)
            return VersionAnswer;

        if(arguments.Count > 1 && string.CompareOrdinal(arguments[0], "restore") == 0)
            return RestoreAnswer(Path.GetFileNameWithoutExtension(arguments[1]));

        if(arguments.Count > 1 && string.CompareOrdinal(arguments[0], "msbuild") == 0)
            return RunMsBuild(arguments);

        return new ProcessResult(1, string.Empty, "error: the fake dotnet does not know " + string.Join(" ", arguments));
    }

    private ProcessResult RunMsBuild(IReadOnlyList<string> arguments)
    {
        var project = FindProject(arguments[1].Replace('\\', '/'));

        if(project == null)
            return new ProcessResult(1, string.Empty, "error MSB1009: Project file does not exist.");

        var framework = ReadProperty(arguments, "-p:TargetFramework=", null);

        if(arguments.Contains("-t:Build", StringComparer.Ordinal))
        {
            if(framework == null)
                framework = string.Empty;

            return Build(project, framework, arguments);
        }

        if(arguments.Contains("-getItem:Compile", StringComparer.Ordinal))
            return new ProcessResult(0, DescribeUnit(FindUnit(project, framework)), string.Empty);

        return new ProcessResult(0, DescribeFrameworks(project), string.Empty);
    }

    private ProcessResult Build(FakeProject project, string framework, IReadOnlyList<string> arguments)
    {
        var logPath = ReadProperty(arguments, "-p:CommitFenceLog=");
        var letThrough = ReadLetThrough(arguments);
        var call = new BuildCall(project.Name, framework, logPath, letThrough);

        lock(_syncRoot)
            Builds.Add(call);

        var answer = AnswerBuild(project, call);

        if(answer.Log != null)
            File.WriteAllText(logPath, answer.Log);

        if(answer.TimedOut)
            return new ProcessResult(-2, string.Empty, "dotnet did not finish within 1200 seconds and was stopped.", true);

        if(answer.ExitCode == 0)
            File.WriteAllLines(ReadProperty(arguments, "-p:CommitFenceManifest="), DescribeManifest(project, framework, call));

        return new ProcessResult(answer.ExitCode, answer.Output, string.Empty);
    }

    /// <summary>
    /// What the real target writes after the compile, also when the compile was skipped.
    /// </summary>
    private List<string> DescribeManifest(FakeProject project, string framework, BuildCall call)
    {
        var unit = FindUnit(project, framework);
        var lines = new List<string> { "errorlog|" + (LogIsAsked(call) ? "True" : "False"), "prop|TargetFramework=" + framework };

        foreach(var path in unit.Compiles)
        {
            lines.Add("source|" + FullPath(path));
        }

        foreach(var reference in unit.References)
        {
            var referenced = FindProject(FullPath(reference));

            if(referenced == null)
                throw new InvalidOperationException("The fake tree has no project for reference " + reference + ".");

            lines.Add("reference|" + FullPath(AssemblyPath(referenced.Units[0])));
        }

        lines.AddRange(ManifestAdditions(call));

        if(ManifestIsClosed(call))
            lines.Add("end|manifest");

        return lines;
    }

    private string FullPath(string relative)
    {
        return Path.GetFullPath(Path.Combine(_tree, relative)).Replace('\\', '/');
    }

    private static string DescribeFrameworks(FakeProject project)
    {
        var frameworks = new List<string>();

        foreach(var unit in project.Units)
        {
            frameworks.Add(unit.Framework);
        }

        var single = frameworks.Count == 1 ? frameworks[0] : string.Empty;
        var properties = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["TargetFramework"] = single,
            ["TargetFrameworks"] = string.Join(";", frameworks)
        };
        var answer = new MsBuildWire(properties);

        return JsonSerializer.Serialize(answer, WireJsonContext.Default.MsBuildWire);
    }

    private string DescribeUnit(FakeUnit unit)
    {
        var properties = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DefineConstants"] = string.Join(SymbolSeparator, unit.Defines),
            ["CustomAfterDirectoryBuildTargets"] = string.Empty
        };
        var items = new Dictionary<string, List<MsBuildItemWire>>(StringComparer.Ordinal)
        {
            ["Compile"] = DescribeItems(unit.Compiles),
            ["ProjectReference"] = DescribeItems(unit.References),
            ["IntermediateAssembly"] = new List<MsBuildItemWire> { new MsBuildItemWire(FullPath(AssemblyPath(unit))) }
        };
        var answer = new MsBuildWire(properties, items);

        return JsonSerializer.Serialize(answer, WireJsonContext.Default.MsBuildWire);
    }

    private BuildAnswer AnswerBuild(FakeProject project, BuildCall call)
    {
        var script = BuildAnswerFor;

        if(script != null)
        {
            var answer = script(call);

            if(answer != null)
                return answer;
        }

        var unit = FindUnit(project, call.Framework);

        return new BuildAnswer(0, SarifLogText.CleanLog(project.Name, unit.Compiles.Count));
    }

    private FakeProject FindProject(string path)
    {
        foreach(var project in _projects)
        {
            if(string.CompareOrdinal(FullPath(project.Path), path) == 0)
                return project;
        }

        return null;
    }

    private static FakeUnit FindUnit(FakeProject project, string framework)
    {
        foreach(var unit in project.Units)
        {
            if(string.CompareOrdinal(unit.Framework, framework) == 0)
                return unit;
        }

        throw new InvalidOperationException("The fake project " + project.Name + " has no unit for " + framework + ".");
    }

    private static string AssemblyPath(FakeUnit unit)
    {
        if(unit.IntermediateAssembly != null)
            return unit.IntermediateAssembly;

        return "obj/Debug/" + unit.Framework + "/fake.dll";
    }

    private List<MsBuildItemWire> DescribeItems(IReadOnlyList<string> paths)
    {
        var items = new List<MsBuildItemWire>(paths.Count);

        foreach(var path in paths)
        {
            items.Add(new MsBuildItemWire(FullPath(path)));
        }

        return items;
    }

    private static List<string> ReadLetThrough(IReadOnlyList<string> arguments)
    {
        var text = ReadProperty(arguments, "-p:CommitFenceLetThrough=").AsSpan();
        var letThrough = new List<string>();

        foreach(var range in text.Split("%3B"))
        {
            var value = text[range];

            if(value.Length > 0)
                letThrough.Add(value.ToString());
        }

        return letThrough;
    }

    private static ProcessResult SuccessfulRestore(string project)
    {
        return new ProcessResult(0, string.Empty, string.Empty);
    }

    private static IReadOnlyList<string> NoManifestAdditions(BuildCall call)
    {
        return new List<string>();
    }

    private static bool Always(BuildCall call)
    {
        return true;
    }

    private static string ReadProperty(IReadOnlyList<string> arguments, string prefix, string missing = "")
    {
        foreach(var argument in arguments)
        {
            var text = argument.AsSpan();

            if(text.StartsWith(prefix, StringComparison.Ordinal))
                return text.Slice(prefix.Length).ToString().Replace("%25", "%", StringComparison.Ordinal);
        }

        return missing;
    }
}