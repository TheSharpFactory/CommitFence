using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;
using CF.Core.Texts;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Restores the packages of the projects to build using only what is already on the machine.
/// </summary>
/// <remarks>
/// The only package source is the machine's own packages folder, as the repository's settings name it (the sources of
/// the build and the additional sources of a project are both replaced, and the configuration is one of ours), so
/// NuGet finds only what is already on the machine, also for a version that floats; the audit, which asks the network
/// for known vulnerabilities, is off. A package that is not there fails the restore and the review says so.
/// </remarks>
internal sealed class PackageRestorer
{
    private static readonly string[] _packageErrorCodes = new string[] { "NU1100", "NU1101", "NU1102", "NU1103", "NU1301" };
    private static readonly string[] _packagesFolderQuestion = new string[] { "nuget", "locals", "global-packages", "--list" };

    private static string PackagesFolderLabel { get; } = "global-packages:";
    private static string ErrorPrefix { get; } = "error NU";
    private static string ErrorWord { get; } = "error ";
    private static string NoPackagesTail { get; } = " No packages exist";
    private static int MaxReportedProblems { get; } = 3;

    private readonly DotnetTool _dotnet;
    private readonly ToolchainTargets _targets;

    public PackageRestorer(DotnetTool dotnet, ToolchainTargets targets)
    {
        _dotnet = dotnet;
        _targets = targets;
    }

    /// <summary>
    /// Restores every project of the plan, starting from the ones no other project of the plan references.
    /// </summary>
    /// <returns>
    /// For each project that could not be restored, a plain reason.
    /// </returns>
    /// <remarks>
    /// When a restore from a project fails, each project it reaches is restored on its own, so that only the projects
    /// that really fail are named.
    /// </remarks>
    public Dictionary<string, string> Restore(BuildPlan plan, UnitGraph graph, string treeFolder)
    {
        var projects = new List<string>();
        var plannedProjects = new HashSet<string>(ToolchainPaths.Comparer);

        foreach(var unit in plan.Order)
        {
            if(plannedProjects.Add(unit.Project.Path))
                projects.Add(unit.Project.Path);
        }

        var referenced = CollectReferencedProjects(projects, graph);
        var state = new PackageRestoreState(plannedProjects, graph, treeFolder, _targets.EnsureOfflineSource(FindPackagesFolder(treeFolder)));

        foreach(var project in projects)
        {
            if(referenced.Contains(project))
                continue;

            RestoreRoot(project, state);
        }

        return state.Failures;
    }

    private void RestoreRoot(string root, PackageRestoreState state)
    {
        var members = PlannedMembersOf(root, state.PlannedProjects, state.Graph);
        var rootResult = Run(root, false, state);

        if(rootResult.ExitCode == 0)
        {
            state.Restored.UnionWith(members);
            return;
        }

        if(rootResult.TimedOut)
        {
            FailAll(members, rootResult, state);
            return;
        }

        foreach(var project in members)
        {
            if(state.Restored.Contains(project) || state.Failures.ContainsKey(project))
                continue;

            var result = Run(project, true, state);

            if(result.ExitCode == 0)
            {
                state.Restored.Add(project);
            }
            else
            {
                state.Failures[project] = DescribeFailure(result);
            }
        }
    }

    private static void FailAll(List<string> members, ProcessResult timedOut, PackageRestoreState state)
    {
        foreach(var project in members)
        {
            if(state.Restored.Contains(project) || state.Failures.ContainsKey(project))
                continue;

            state.Failures[project] = DescribeFailure(timedOut);
        }
    }

    /// <summary>
    /// Restores one project without the network: under the repository's own configuration first, then, when packages
    /// are still missing, under the configuration of ours.
    /// </summary>
    /// <remarks>
    /// The repository's configuration may name fallback folders that hold a package. The configuration of ours has the
    /// machine's packages folder as its only source, which a package source mapping of the repository would leave out.
    /// </remarks>
    private ProcessResult Run(string project, bool alone, PackageRestoreState state)
    {
        var arguments = new List<string> { "restore", project, "-nologo", "-v:q", "-p:RestoreSources=" + state.Source.Folder, "-p:RestoreAdditionalProjectSources=", "-p:NuGetAudit=false" };

        if(alone)
            arguments.Add("--no-dependencies");

        var result = _dotnet.Run(state.TreeFolder, arguments, DotnetTimeLimits.PackageRestore);

        if(result.ExitCode == 0 || result.TimedOut || state.Source.ConfigurationFile == null)
            return result;

        if(ListPackageProblems(result).Count == 0)
            return result;

        arguments.Add("--configfile");
        arguments.Add(state.Source.ConfigurationFile);

        return _dotnet.Run(state.TreeFolder, arguments, DotnetTimeLimits.PackageRestore);
    }

    /// <summary>
    /// Asks the SDK, in the tree, where the machine keeps its packages: the answer follows the repository's own settings.
    /// </summary>
    /// <returns>
    /// The folder, or null when the SDK did not say.
    /// </returns>
    private string FindPackagesFolder(string treeFolder)
    {
        var answer = _dotnet.Run(treeFolder, _packagesFolderQuestion, DotnetTimeLimits.SdkQuestion);

        if(answer.ExitCode != 0 || string.IsNullOrEmpty(answer.Output))
            return null;

        var remaining = answer.Output.AsSpan();

        while(remaining.Length > 0)
        {
            var line = TextPieces.TakeNext(ref remaining, '\n').Trim();

            if(!line.StartsWith(PackagesFolderLabel.AsSpan(), StringComparison.Ordinal))
                continue;

            var folder = line.Slice(PackagesFolderLabel.Length).Trim();

            if(folder.IsEmpty)
                return null;

            return Path.TrimEndingDirectorySeparator(folder.ToString());
        }

        return null;
    }

    private static string DescribeFailure(ProcessResult result)
    {
        if(result.TimedOut)
            return "restoring its packages did not finish (" + DotnetTool.SummarizeErrors(result) + "), so it was not built. Run dotnet restore on the solution, then try again.";

        var problems = ListPackageProblems(result);

        if(problems.Count > 0)
            return "packages it needs are not on this machine, and a review never uses the network (" + string.Join("; ", problems) + "). Run dotnet restore on the solution while online, then try again.";

        return "its packages could not be restored (" + DotnetTool.SummarizeErrors(result) + "). Run dotnet restore on the solution, then try again.";
    }

    private static List<string> ListPackageProblems(ProcessResult result)
    {
        var problems = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        CollectPackageProblems(result.Output, problems, seen);
        CollectPackageProblems(result.Error, problems, seen);

        return problems;
    }

    private static void CollectPackageProblems(string text, List<string> problems, HashSet<string> seen)
    {
        if(string.IsNullOrEmpty(text) || problems.Count >= MaxReportedProblems)
            return;

        var remaining = text.AsSpan();

        while(remaining.Length > 0 && problems.Count < MaxReportedProblems)
        {
            var rawLine = TextPieces.TakeNext(ref remaining, '\n');

            var line = rawLine.Trim();

            if(line.IsEmpty)
                continue;

            var start = line.IndexOf(ErrorPrefix.AsSpan(), StringComparison.Ordinal);

            if(start < 0)
                continue;

            var problemSpan = line.Slice(start + ErrorWord.Length);
            var tail = problemSpan.IndexOf(NoPackagesTail.AsSpan(), StringComparison.Ordinal);

            if(tail > 0)
                problemSpan = problemSpan.Slice(0, tail);

            if(!IsPackageErrorCode(problemSpan))
                continue;

            var problem = problemSpan.ToString();

            if(seen.Add(problem))
                problems.Add(problem);
        }
    }

    private static bool IsPackageErrorCode(ReadOnlySpan<char> problem)
    {
        foreach(var code in _packageErrorCodes)
        {
            if(problem.StartsWith(code.AsSpan(), StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static HashSet<string> CollectReferencedProjects(List<string> projects, UnitGraph graph)
    {
        var referenced = new HashSet<string>(ToolchainPaths.Comparer);

        foreach(var project in projects)
        {
            foreach(var reference in graph.ReferencedProjectsOf(project))
            {
                referenced.Add(reference);
            }
        }

        return referenced;
    }

    private static List<string> PlannedMembersOf(string root, HashSet<string> plannedProjects, UnitGraph graph)
    {
        var members = new List<string>();

        foreach(var path in ClosureOf(root, graph))
        {
            if(plannedProjects.Contains(path))
                members.Add(path);
        }

        return members;
    }

    private static List<string> ClosureOf(string root, UnitGraph graph)
    {
        var found = new HashSet<string>(ToolchainPaths.Comparer) { root };
        var ordered = new List<string> { root };
        var pending = new Stack<string>();

        pending.Push(root);

        while(pending.Count > 0)
        {
            foreach(var reference in graph.ReferencedProjectsOf(pending.Pop()))
            {
                if(found.Add(reference))
                {
                    ordered.Add(reference);
                    pending.Push(reference);
                }
            }
        }

        return ordered;
    }
}