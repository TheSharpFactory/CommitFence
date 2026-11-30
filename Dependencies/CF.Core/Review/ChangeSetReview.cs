using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// Reviews one change set, read from a private copy of exactly its tree (or, for a review without a build, from the
/// working folder, except for the files the working folder holds in another version than the tree, which are read from
/// git): the syntax rules on the files of the change set (the files a push changed, or every file under the
/// folder of a whole review), each read in every way the build compiles it, then the rules that need meaning and the
/// structure rules, judged from what the language's own tools answered. A review with no build gives each file of code to
/// the analysis of its language instead; the review of a whole folder on command gives the files of code of a language to
/// its analysis together, as one folder.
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
            // a review without a build reads the files where they are: nothing is checked out for it
            var folder = run.WithoutBuild ? repository.WorkFolder : _snapshots.MoveTo(repository, changeSet.Tree);
            var tree = new TreeUnderReview(repository, changeSet, folder, settingsPath);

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
        var toolchainWork = run.WithoutBuild ? new List<ToolchainWork>() : _toolchains.FindWork(tree);

        NoteFilesNotLookedAt(tree, toolchainWork, run);
        var workFolder = tree.GivenSettingsPath == null ? tree.Repository.WorkFolder : null;

        if(_settings.RefusesOlderProgram(tree.SettingsPath(), run, workFolder))
        {
            run.MarkStructureIncomplete();
            return;
        }

        var toReview = FilesToReview(tree.ChangeSet);

        if(toReview.Count == 0 && toolchainWork.Count == 0 && !tree.ChangesTheSettingsOfTheTree())
            return;

        // a settings file that is there is always read strictly, also when it is the only thing the push changes
        var settings = _settings.Load(tree.SettingsPath(), NeedsSettings(toReview), workFolder);

        var files = new ChangeSetFiles(tree, toReview, settings);

        SettingsInTree.NoteSharedRules(settings, run);
        try
        {
            if(run.ReviewsFolder)
            {
                // the files of code of a folder on command are judged together by the analysis of their language, with no build
                ReviewFolder(files, run);
            }
            else if(run.WithoutBuild)
            {
                // each file of code is judged by the analysis of its language, with no build
                ReviewFilesWithoutBuild(files, run);
            }
            else
            {
                CollectFindings(files, toolchainWork, run);
            }
        }
        finally
        {
            var policies = new ChangeSetPolicies(_git, _languages, files, run);
            var strictness = settings == null ? null : settings.Strictness;
            var rules = settings == null ? null : settings.ActiveRules;

            run.ApplyPolicies(strictness == null ? Strictness.Standard : strictness, policies.ReadExemptions, rules, policies.ReadFileRules);
        }
    }

    private static List<ChangedFile> FilesToReview(ChangeSet changeSet)
    {
        var files = new List<ChangedFile>();

        foreach(var file in changeSet.Files)
        {
            if(file.Language != null && file.Status != ChangeStatus.Deleted)
                files.Add(file);
        }

        return files;
    }

    /// <summary>
    /// Whether the files need a settings file: a file that is read only when a rule is about it (a project or solution
    /// file) does not, so a change to it alone reviews as it did before such files were read.
    /// </summary>
    private bool NeedsSettings(IReadOnlyList<ChangedFile> files)
    {
        foreach(var file in files)
        {
            var language = ReviewLanguages.OwnerOf(_languages, file.Path);

            if(language == null || !language.ReadsOnlyWithApplicableRules(file.Path))
                return true;
        }

        return false;
    }

    private void CollectFindings(ChangeSetFiles files, IReadOnlyList<ToolchainWork> toolchainWork, ReviewRun run)
    {
        var settings = files.Settings;
        var tree = files.Tree;
        var outcomes = _toolchains.Run(tree, toolchainWork, NeedsAllAssemblyNames(settings));

        run.RanBuild |= RanBuild(outcomes);

        var sources = ReviewFiles(files, ToolchainStage.ReadingsOf(outcomes), run);
        var answers = ToolchainStage.Record(outcomes, tree.ChangeSet, run);

        if(settings == null)
            return;

        // a change with no file of code gives the rules that judge code nothing to judge: that is a complete review, not a rule that was not run
        if(sources.Count > 0)
            MeaningRulePass.Run(new MeaningRulePassRequest { Rules = settings.ActiveRules, Sources = sources, Answers = answers, Languages = _languages }, run);

        _structureReview.Run(tree, settings, answers, run);
    }

    private static bool NeedsAllAssemblyNames(RuleSettings settings)
    {
        if(settings == null || settings.Structure.IsEmpty)
            return false;

        foreach(var module in settings.Structure.Modules)
        {
            if(module.IsNamedByFolder)
                return true;
        }

        return false;
    }

    private static bool RanBuild(List<ToolchainOutcome> outcomes)
    {
        foreach(var outcome in outcomes)
        {
            if(outcome.Result.RanBuild)
                return true;
        }

        return false;
    }

    private static void NoteFilesNotLookedAt(TreeUnderReview tree, IReadOnlyList<ToolchainWork> toolchainWork, ReviewRun run)
    {
        var count = ToolchainStage.CountNotLookedAt(tree, toolchainWork);

        if(count > 0)
            run.AddNote($"{count} {tree.ChangeSet.NameOfFiles(count)} of no known language {(count == 1 ? "was" : "were")} not looked at.");
    }

    private void ReviewFolder(ChangeSetFiles files, ReviewRun run)
    {
        var settings = files.Settings;

        if(settings == null)
            return;

        var wholeFolder = files.Tree.ChangeSet.WholeFolder;

        _fileReviewer.ReviewFolder(new FolderReviewRequest
        {
            Files = files.Files,
            TreeFolder = files.Tree.Folder,
            WholeFolder = wholeFolder == null ? string.Empty : wholeFolder,
            Rules = settings.ActiveRules,
            Run = run
        });
    }

    /// <summary>
    /// The files of the change set, with no build. They are read where they are, in the working folder, except the ones the
    /// working folder holds in another version than the tree under review: those are judged from the text git holds.
    /// </summary>
    private void ReviewFilesWithoutBuild(ChangeSetFiles files, ReviewRun run)
    {
        if(files.Settings == null)
            return;

        var differing = FindFilesDifferingInWorkFolder(files);

        ReviewFiles(files, Array.Empty<FileReading>(), differing, run);
    }

    /// <summary>
    /// Which of the files to review the working folder holds in another version than the tree under review, asked of git
    /// once for all of them. A failure of git is not caught: the change set is then not reviewed.
    /// </summary>
    private HashSet<string> FindFilesDifferingInWorkFolder(ChangeSetFiles files)
    {
        var paths = new List<string>(files.Files.Count);

        foreach(var file in files.Files)
        {
            paths.Add(file.Path);
        }

        // a staged tree is compared with the index the caller works with, a commit's tree with the repository's own
        var changeSet = files.Tree.ChangeSet;
        var differing = _git.PathsDifferingInWorkFolder(files.Tree.Repository, changeSet.Tree, paths, changeSet.Origin);

        return new HashSet<string>(differing, StringComparer.Ordinal);
    }

    private List<ReadSource> ReviewFiles(ChangeSetFiles files, IReadOnlyList<FileReading> readings, ReviewRun run)
    {
        return ReviewFiles(files, readings, new HashSet<string>(StringComparer.Ordinal), run);
    }

    private List<ReadSource> ReviewFiles(ChangeSetFiles files, IReadOnlyList<FileReading> readings, HashSet<string> differing, ReviewRun run)
    {
        var sources = new List<ReadSource>();
        var settings = files.Settings;

        if(settings == null)
            return sources;

        foreach(var file in files.Files)
        {
            var readingsOfFile = new List<FileReading>();

            foreach(var reading in readings)
            {
                if(string.CompareOrdinal(reading.Path, file.Path) == 0)
                    readingsOfFile.Add(reading);
            }

            var textFromGit = (string)null;

            if(differing.Contains(file.Path))
            {
                textFromGit = _git.ReadFile(files.Tree.Repository, files.Tree.ChangeSet.Tree, file.Path);

                if(textFromGit == null)
                {
                    run.AddCoverage(file.Path, CoverageStatus.Failed, "cannot be read from git");
                    continue;
                }
            }

            var fileToReview = new FileToReview(file.Path, Path.Combine(files.Tree.Folder, file.Path)) { Change = file, Readings = readingsOfFile, WithoutBuild = run.WithoutBuild, TextFromGit = textFromGit };
            var source = _fileReviewer.Review(fileToReview, settings.ActiveRules, run);

            if(source != null)
                sources.Add(source);
        }

        return sources;
    }
}