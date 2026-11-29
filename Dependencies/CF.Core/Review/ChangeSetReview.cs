using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.Core.Review;

/// <summary>
/// Reviews one change set, read from a private copy of exactly its tree: the syntax rules on the files of the change
/// set (the files a push changed, or every file under the folder of a whole review), each read in every way the build
/// compiles it, then the rules that need meaning and the structure rules, judged from what the language's own tools
/// answered.
/// </summary>
/// <remarks>
/// A change set whose tree cannot be reviewed, for whatever reason, is recorded as not reviewed and the review goes on
/// with the next one.
/// </remarks>
public sealed class ChangeSetReview
{
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly ISnapshotStore _snapshots;
    private readonly SettingsInTree _settings;
    private readonly FileReviewer _fileReviewer;
    private readonly ToolchainStage _toolchains;
    private readonly StructureReview _structureReview;
    private readonly IGit _git;

    /// <summary>
    /// Creates the review.
    /// </summary>
    /// <param name="parts">The languages, stores and stages the review works with.</param>
    public ChangeSetReview(ChangeSetReviewParts parts)
    {
        _languages = parts.Languages;
        _snapshots = parts.Snapshots;
        _settings = parts.Settings;
        _fileReviewer = parts.FileReviewer;
        _toolchains = parts.Toolchains;
        _structureReview = parts.StructureReview;
        _git = parts.Git;
    }

    internal void Review(RepositoryLocation repository, ChangeSet changeSet, string settingsPath, ReviewRun run)
    {
        run.AddNote(changeSet.Note);
        if(changeSet.RuleFilesChanged.Count > 0)
            run.AddNote("Rule files changed: " + string.Join(", ", changeSet.RuleFilesChanged) + ".");

        if(changeSet.HasUncommittedWork)
            run.MarkUncommittedWork();

        if(changeSet.Tree.Length == 0)
            return;

        try
        {
            var tree = new TreeUnderReview(repository, changeSet, _snapshots.MoveTo(repository, changeSet.Tree), settingsPath);

            ReviewTree(tree, run);
        }
        catch(Exception exception) when(!ReviewBoundary.PassesThrough(exception))
        {
            run.MarkStructureIncomplete();
            run.AddCoverage(changeSet.Label, CoverageStatus.Failed, DescribeFailure(exception));
        }
    }

    private static string DescribeFailure(Exception exception)
    {
        if(ReviewBoundary.IsExpected(exception))
            return FailureText.Describe(exception);

        return "an error nobody expected stopped the review of this change: " + ReviewBoundary.MessageOf(exception);
    }

    /// <summary>
    /// The steps in order: the toolchains first, because they say how each file is compiled; then the files; then the
    /// rules that need meaning; then the structure.
    /// </summary>
    private void ReviewTree(TreeUnderReview tree, ReviewRun run)
    {
        var toolchainWork = run.Quick ? new List<ToolchainWork>() : _toolchains.FindWork(tree);

        NoteFilesNotLookedAt(tree, toolchainWork, run);
        var workFolder = tree.GivenSettingsPath == null ? tree.Repository.WorkFolder : null;

        if(_settings.RefusesOlderProgram(tree.SettingsPath(), run, workFolder))
        {
            run.MarkStructureIncomplete();
            return;
        }

        var toReview = tree.ChangeSet.Files.Where(file => file.Language != null && file.Status != ChangeStatus.Deleted).ToList();

        if(toReview.Count == 0 && toolchainWork.Count == 0 && !tree.ChangesTheSettingsOfTheTree())
            return;

        // a settings file that is there is always read strictly, also when it is the only thing the push changes
        var settings = _settings.Load(tree.SettingsPath(), NeedsSettings(toReview), workFolder);

        SettingsInTree.NoteSharedRules(settings, run);
        try
        {
            if(run.Quick)
            {
                ReviewFiles(tree, toReview, settings, Array.Empty<FileReading>(), run);
            }
            else
            {
                CollectFindings(tree, toReview, settings, toolchainWork, run);
            }
        }
        finally
        {
            run.ApplyPolicies(settings?.Strictness ?? Strictness.Standard, finding => ReadExemptions(tree, finding, run),
                settings?.ActiveRules, () => ReadFileRules(tree, settings));
        }
    }

    /// <summary>
    /// Whether the files need a settings file: a file that is read only when a rule is about it (a project or solution
    /// file) does not, so a change to it alone reviews as it did before such files were read.
    /// </summary>
    private bool NeedsSettings(IReadOnlyList<ChangedFile> files)
    {
        foreach(var file in files)
        {
            var language = _languages.FirstOrDefault(candidate => candidate.OwnsFile(file.Path));

            if(language == null || !language.ReadsOnlyWithApplicableRules(file.Path))
                return true;
        }

        return false;
    }

    private List<FileRule> ReadFileRules(TreeUnderReview tree, RuleSettings settings)
    {
        try
        {
            return new FileRules(_languages).List(SettingsFileName.PathIn(tree.Folder), settings?.Strictness)
                .SelectMany(listing => listing.Rules).ToList();
        }
        catch(RuleChangeException)
        {
            // The build diagnostic can be reported without its rule's display metadata.
            return new List<FileRule>();
        }
    }

    private void CollectFindings(TreeUnderReview tree, IReadOnlyList<ChangedFile> toReview, RuleSettings settings, IReadOnlyList<ToolchainWork> toolchainWork, ReviewRun run)
    {
        var needsAllAssemblyNames = settings != null && !settings.Structure.IsEmpty && settings.Structure.Modules.Any(module => module.IsNamedByFolder);
        var outcomes = _toolchains.Run(tree, toolchainWork, needsAllAssemblyNames);

        run.RanBuild |= outcomes.Exists(outcome => outcome.Result.RanBuild);
        var sources = ReviewFiles(tree, toReview, settings, ToolchainStage.ReadingsOf(outcomes), run);
        var answers = ToolchainStage.Record(outcomes, tree.ChangeSet, run);

        if(settings == null)
            return;

        // a change with no file of code gives the rules that judge code nothing to judge: that is a complete review, not a rule that was not run
        if(sources.Count > 0)
            MeaningRulePass.Run(new MeaningRulePassRequest { Rules = settings.ActiveRules, Sources = sources, Answers = answers, Languages = _languages }, run);

        _structureReview.Run(tree, settings, answers, run);
    }

    private IReadOnlyList<SourceExemption> ReadExemptions(TreeUnderReview tree, Finding finding, ReviewRun run)
    {
        var path = ReachFilter.FindFile(finding.File, tree.ChangeSet.Files)?.Path ?? finding.File;
        var language = _languages.FirstOrDefault(candidate => candidate.OwnsFile(path));

        if(language == null)
            return Array.Empty<SourceExemption>();

        try
        {
            var text = _git.ReadFile(tree.Repository, tree.ChangeSet.Tree, path);

            return text == null ? Array.Empty<SourceExemption>() : ExemptionFilter.Read(language, new CodeFile(path, language.Id, text));
        }
        catch(GitException exception)
        {
            run.AddCoverage(path, CoverageStatus.Failed, "allow comments could not be checked: " + exception.Message);
            return Array.Empty<SourceExemption>();
        }
    }

    private static void NoteFilesNotLookedAt(TreeUnderReview tree, IReadOnlyList<ToolchainWork> toolchainWork, ReviewRun run)
    {
        var count = ToolchainStage.CountNotLookedAt(tree, toolchainWork);

        if(count > 0)
            run.AddNote($"{count} {tree.ChangeSet.NameOfFiles(count)} of no known language {(count == 1 ? "was" : "were")} not looked at.");
    }

    private List<ReadSource> ReviewFiles(TreeUnderReview tree, IReadOnlyList<ChangedFile> toReview, RuleSettings settings, IReadOnlyList<FileReading> readings, ReviewRun run)
    {
        var sources = new List<ReadSource>();

        if(settings == null)
            return sources;

        foreach(var file in toReview)
        {
            var readingsOfFile = readings.Where(reading => string.Equals(reading.Path, file.Path, StringComparison.Ordinal)).ToList();
            var fileToReview = new FileToReview(file.Path, Path.Combine(tree.Folder, file.Path)) { Change = file, Readings = readingsOfFile };
            var source = _fileReviewer.Review(fileToReview, settings.ActiveRules, run);

            if(source != null)
                sources.Add(source);
        }

        return sources;
    }
}