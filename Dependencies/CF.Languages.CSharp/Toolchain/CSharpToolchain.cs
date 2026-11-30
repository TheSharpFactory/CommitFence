using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Languages.CSharp.Meaning;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Checks C# with the team's own compiler, run through the build on the private copy.
/// </summary>
/// <remarks>
/// It finds the projects, asks the build which of them compile the changed files, compiles those and everything that
/// depends on them in dependency order, and reads the compiler's logs, with what our analyzer wrote into them about the
/// meaning of the code. It answers the same question for the tree before a push, from kept answers or by building it.
/// It writes nothing into the reviewed tree except build outputs.
/// </remarks>
internal sealed class CSharpToolchain : IToolchain
{
    private static string LanguageId { get; } = "csharp";

    private readonly IFileSystem _fileSystem;
    private readonly ToolchainTargets _targets;
    private readonly DotnetTool _dotnet;
    private readonly ProjectFinder _finder;
    private readonly SdkCheck _sdkCheck;
    private readonly ProjectEvaluator _evaluator;
    private readonly MeaningAnalyzerFile _analyzer;
    private readonly KeptAnswers _kept;
    private readonly IDataFolder _dataFolder;

    public CSharpToolchain(IProcessRunner processRunner, IFileSystem fileSystem, IDataFolder dataFolder)
    {
        _fileSystem = fileSystem;
        _dataFolder = dataFolder;
        _targets = new ToolchainTargets(fileSystem, dataFolder);
        _dotnet = new DotnetTool(processRunner);
        _finder = new ProjectFinder(fileSystem);
        _sdkCheck = new SdkCheck(_dotnet);
        _evaluator = new ProjectEvaluator(_dotnet);
        _analyzer = new MeaningAnalyzerFile(fileSystem);
        _kept = new KeptAnswers(fileSystem, dataFolder);
    }

    public IReadOnlyList<ChangedFile> FilesOfConcern(string treeFolder, IReadOnlyList<ChangedFile> files)
    {
        var projects = _finder.Find(treeFolder);
        var projectFolders = new List<string>(projects.Count);

        foreach(var project in projects)
        {
            projectFolders.Add(ToolchainPaths.FolderOf(project.Path));
        }

        var concerned = new List<ChangedFile>();

        foreach(var file in files)
        {
            if(IsConcern(treeFolder, file.Path, projectFolders) || (file.PreviousPath != null && IsConcern(treeFolder, file.PreviousPath, projectFolders)))
                concerned.Add(file);
        }

        return concerned;
    }

    /// <summary>
    /// On a push every evaluation failure counts. A whole review judges the
    /// projects under its target only: one outside it that cannot be evaluated counts when a project under review
    /// needs it, and the build walk says so there.
    /// </summary>
    private static bool IsUnderReview(ProjectFile project, ToolchainRequest request)
    {
        if(!request.IsWholeReview)
            return true;

        foreach(var file in request.ChangedFiles)
        {
            if(string.Equals(ToolchainPaths.Combine(request.TreeFolder, file.Path), project.Path, ToolchainPaths.Comparison))
                return true;
        }

        return false;
    }

    public bool IsProjectFile(string path)
    {
        return ChangeSelector.IsProjectFile(path);
    }

    private static bool IsConcern(string treeFolder, string path, IReadOnlyList<string> projectFolders)
    {
        return ChangeSelector.IsConcern(ToolchainPaths.Combine(treeFolder, path), projectFolders);
    }

    public void Forget(string treeFolder)
    {
        try
        {
            new KeptEvidence(_fileSystem, _dataFolder, treeFolder).RemoveExcept(new List<string>());
            _kept.RemoveOf(treeFolder);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // what could not be dropped now is small, and nothing reads it again
        }
    }

    /// <inheritdoc />
    public ToolchainResult Run(ToolchainRequest request)
    {
        var report = new ToolchainReport();

        try
        {
            RunInto(WithRealTree(request), report);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // caught here and not only at the review's own boundary, because the report already holds what the builds
            // before the failure found, and that must not be lost
            report.AddCoverage("C# build", CoverageStatus.Failed, "the build could not be run: " + exception.Message);
        }

        return report.ToResult();
    }

    /// <summary>
    /// The request with the tree under the name the build will see it by: what the compiler writes into its logs is
    /// compared with this folder, and a folder reached through a symbolic link is another text for the same place.
    /// </summary>
    private ToolchainRequest WithRealTree(ToolchainRequest request)
    {
        return new ToolchainRequest
        {
            Tree = request.Tree,
            TreeFolder = _fileSystem.ResolveRealPath(request.TreeFolder),
            LogFolder = request.LogFolder,
            ChangedFiles = request.ChangedFiles,
            IsWholeReview = request.IsWholeReview,
            NeedsAllAssemblyNames = request.NeedsAllAssemblyNames
        };
    }

    private void RunInto(ToolchainRequest request, ToolchainReport report)
    {
        var projects = _finder.Find(request.TreeFolder);

        if(projects.Count == 0)
        {
            report.AddNote("No C# project was found in this tree, so nothing was compiled.");
            ReportNotCovered(SelectPlan(new UnitGraph(new List<ProjectEvaluation>()), request), report);
            return;
        }

        var sdk = _sdkCheck.Check(request.TreeFolder);

        if(sdk.Problem != null)
        {
            report.AddCoverage("C# build", CoverageStatus.Failed, sdk.Problem);
            return;
        }

        if(!_analyzer.Exists())
        {
            report.AddCoverage("C# build", CoverageStatus.Failed, _analyzer.DescribeMissing());
            return;
        }

        var graph = ReadReviewGraph(projects, request);
        var skipped = projects.Count - graph.Evaluations.Count;

        if(skipped > 0)
            report.AddNote($"{skipped} projects the change cannot reach were not loaded.");

        report.SetTreeAssemblies(graph.AssemblyNames());
        foreach(var evaluation in graph.Evaluations)
        {
            if(evaluation.Failure != null && IsUnderReview(evaluation.Project, request))
                report.AddCoverage(evaluation.Project.DisplayName, CoverageStatus.Failed, evaluation.Failure);
        }

        var plan = SelectPlan(graph, request);

        ReportNotCovered(plan, report);

        if(plan.Order.Count == 0)
            return;

        report.AddReadings(FileReadings.Find(graph, plan, request.TreeFolder, request.ChangedFiles));
        Compile(new CompileRun
        {
            TreeFolder = request.TreeFolder,
            LogFolder = request.LogFolder,
            IsWholeReview = request.IsWholeReview,
            SdkVersion = sdk.Version,
            Graph = graph,
            Plan = plan,
            Report = report
        });
        KeepAnswers(request.Tree, request.TreeFolder, sdk.Version, report);
        if(skipped == 0)
            RemoveEvidenceOfGoneProjects(request.TreeFolder, graph);
    }

    private UnitGraph ReadReviewGraph(IReadOnlyList<ProjectFile> projects, ToolchainRequest request)
    {
        if(request.IsWholeReview || request.NeedsAllAssemblyNames || ChangeSelector.RequiresAllProjects(request.ChangedFiles))
            return new UnitGraph(_evaluator.EvaluateAll(projects, request.TreeFolder));

        var reach = new ProjectReach(_fileSystem, request, projects);
        var evaluations = new List<ProjectEvaluation>();
        var evaluated = new HashSet<string>(ToolchainPaths.Comparer);
        var pending = reach.Pending(evaluated);

        while(true)
        {
            var batch = _evaluator.EvaluateAll(pending, request.TreeFolder);

            evaluations.AddRange(batch);
            foreach(var evaluation in batch)
            {
                evaluated.Add(evaluation.Project.Path);
            }

            if(evaluations.Count < projects.Count && ChangeSelector.RequiresDeletedSourceFallback(evaluations, request.TreeFolder, request.ChangedFiles))
            {
                var remaining = new List<ProjectFile>();

                foreach(var project in projects)
                {
                    if(!evaluated.Contains(project.Path))
                        remaining.Add(project);
                }

                evaluations.AddRange(_evaluator.EvaluateAll(remaining, request.TreeFolder));
                return new UnitGraph(evaluations);
            }

            var graph = new UnitGraph(evaluations);
            var referenced = new List<string>();

            foreach(var unit in SelectPlan(graph, request).Order)
            {
                referenced.AddRange(unit.ReferencedProjects);
            }

            // The builds may need prerequisites that do not themselves see the change.
            reach.Include(referenced);
            pending = reach.Pending(evaluated);
            if(pending.Count == 0)
                return graph;
        }
    }

    /// <summary>
    /// Removes what was kept for projects that no longer exist, after every project of the tree was loaded.
    /// </summary>
    private void RemoveEvidenceOfGoneProjects(string treeFolder, UnitGraph graph)
    {
        foreach(var evaluation in graph.Evaluations)
        {
            if(evaluation.Failure != null)
                return;
        }

        var partKeys = new List<string>(graph.Units.Count);

        foreach(var unit in graph.Units)
        {
            partKeys.Add(unit.PartKeyIn(treeFolder));
        }

        try
        {
            new KeptEvidence(_fileSystem, _dataFolder, treeFolder).RemoveExcept(partKeys);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // only a cleaning: the next review tries again
        }
    }

    private static BuildPlan SelectPlan(UnitGraph graph, ToolchainRequest request)
    {
        return request.IsWholeReview
            ? ChangeSelector.SelectForWholeReview(graph, request.TreeFolder, request.ChangedFiles)
            : ChangeSelector.SelectForChange(graph, request.TreeFolder, request.ChangedFiles);
    }

    /// <summary>
    /// The answers for another tree than the one under review, for the parts asked for.
    /// </summary>
    /// <remarks>
    /// Answers kept under the same key are used; otherwise the parts are built in the private copy, which already holds
    /// that tree. A tree that cannot be built gives answers with gaps.
    /// </remarks>
    public MeaningAnswers AnswerFor(MeaningRequest requested)
    {
        var request = new MeaningRequest(requested.Tree, _fileSystem.ResolveRealPath(requested.TreeFolder), requested.LogFolder, requested.Parts);
        var sdk = _sdkCheck.Check(request.TreeFolder);

        if(sdk.Problem != null)
            return MeaningAnswers.Missing(LanguageId, sdk.Problem);

        if(!_analyzer.Exists())
            return MeaningAnswers.Missing(LanguageId, _analyzer.DescribeMissing());

        var kept = _kept.Find(MeaningKey.Create(request.Tree, sdk.Version, _analyzer.Hash()), request.TreeFolder, request.Parts);

        if(kept != null)
            return MeaningAnswerBuilder.Build(kept, new List<string>(), new List<string>(), new List<string>());

        var report = new ToolchainReport();

        BuildParts(request, sdk.Version, report);

        return report.ToAnswers();
    }

    private void BuildParts(MeaningRequest request, string sdkVersion, ToolchainReport report)
    {
        var projects = _finder.Find(request.TreeFolder);

        if(projects.Count == 0)
            return;

        var graph = new UnitGraph(_evaluator.EvaluateAll(projects, request.TreeFolder));

        foreach(var evaluation in graph.Evaluations)
        {
            if(evaluation.Failure != null)
                report.AddCoverage(evaluation.Project.DisplayName, CoverageStatus.Failed, evaluation.Failure);
        }

        var plan = ChangeSelector.SelectParts(graph, request.TreeFolder, request.Parts);

        if(plan.Order.Count == 0)
            return;

        Compile(new CompileRun
        {
            TreeFolder = request.TreeFolder,
            LogFolder = request.LogFolder,
            IsWholeReview = false,
            SdkVersion = sdkVersion,
            Graph = graph,
            Plan = plan,
            Report = report
        });
        KeepAnswers(request.Tree, request.TreeFolder, sdkVersion, report);
    }

    /// <summary>
    /// Keeps complete answers under the key of the tree, so that the next push, whose tree before is this one, needs no
    /// second build.
    /// </summary>
    /// <remarks>
    /// Keeping is only a saving: a file that cannot be written never fails a review.
    /// </remarks>
    private void KeepAnswers(string tree, string treeFolder, string sdkVersion, ToolchainReport report)
    {
        if(!report.ToAnswers().IsComplete || report.Facts.Count == 0)
            return;

        try
        {
            _kept.Save(MeaningKey.Create(tree, sdkVersion, _analyzer.Hash()), treeFolder, report.Facts);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            report.AddNote("The answers for this tree could not be kept for the next review: " + exception.Message);
        }
    }

    private static void ReportNotCovered(BuildPlan plan, ToolchainReport report)
    {
        foreach(var path in plan.NotCovered)
        {
            report.AddCoverage(path, CoverageStatus.Failed, "not covered: no project compiles this file, so the build did not check it");
        }
    }

    private void Compile(CompileRun run)
    {
        var targetsPath = _targets.EnsureTargetsFile();
        var restorer = new PackageRestorer(_dotnet, _targets);
        var packageImports = new RestoredPackageImports(_fileSystem, run.Plan);
        var restoreFailures = restorer.Restore(run.Plan, run.Graph, run.TreeFolder);

        EvaluateAgainAfterRestore(packageImports, run.TreeFolder);

        var evidenceKey = new EvidenceKey(_fileSystem, run.TreeFolder, run.SdkVersion, _analyzer.Hash());
        var builder = new UnitBuilder(new UnitBuilderParts
        {
            FileSystem = _fileSystem,
            Dotnet = _dotnet,
            TreeFolder = run.TreeFolder,
            LogFolder = run.LogFolder,
            TargetsPath = targetsPath,
            MeaningPath = _analyzer.Path,
            EvidenceKey = evidenceKey,
            KeptEvidence = new KeptEvidence(_fileSystem, _dataFolder, run.TreeFolder),
            IsWholeReview = run.IsWholeReview
        });

        try
        {
            new BuildWalker(builder, run.Graph).Walk(run.Plan, restoreFailures, run.Report);
        }
        finally
        {
            run.Report.RanBuild = builder.RanBuild;
        }
    }

    /// <summary>
    /// Evaluates again the projects whose packages the restore just brought or changed, so that the facts of a project
    /// are the ones the build sees: what a package sets is not there before the first restore of a tree.
    /// </summary>
    /// <remarks>
    /// Only the facts of the project are taken from this second evaluation; the plan stays the one the restore followed.
    /// </remarks>
    private void EvaluateAgainAfterRestore(RestoredPackageImports packageImports, string treeFolder)
    {
        var changed = packageImports.FindChanged();

        if(changed.Count > 0)
            _evaluator.EvaluateAll(changed, treeFolder);
    }
}