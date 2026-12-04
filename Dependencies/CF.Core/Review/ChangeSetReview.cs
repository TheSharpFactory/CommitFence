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
/// Reviews one change set, read from the working folder, except for the files the working folder holds in another
/// version than the tree, which are read from git: each file of code goes to the analysis of its language; the review of
/// a whole folder on command gives the files of code of a language to its analysis together, as one folder.
/// </summary>
/// <remarks>
/// A change set whose tree cannot be reviewed, for whatever reason, is recorded as not reviewed and the review goes on
/// with the next one.
/// </remarks>
public sealed class ChangeSetReview
{
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly SettingsInTree _settings;
    private readonly FileReviewer _fileReviewer;
    private readonly IGit _git;
    private readonly LinkedFiles _linkedFiles;

    /// <summary>
    /// Creates the review.
    /// </summary>
    /// <param name="parts">The languages and stores the review works with.</param>
    public ChangeSetReview(ChangeSetReviewParts parts)
    {
        _languages = parts.Languages;
        _settings = parts.Settings;
        _fileReviewer = parts.FileReviewer;
        _git = parts.Git;
        _linkedFiles = new LinkedFiles(parts.FileSystem, parts.Git);
    }

    internal void Review(RepositoryLocation repository, ChangeSet changeSet, string settingsPath, ReviewRun run)
    {
        run.AddNote(changeSet.Note);
        if(changeSet.RuleFilesChanged.Count > 0)
            run.AddNote("Rule files changed: " + string.Join(", ", changeSet.RuleFilesChanged) + ".");

        if(changeSet.Tree.Length == 0)
            return;

        try
        {
            // the files are read where they are: nothing is checked out for a review
            var tree = new TreeUnderReview(repository, changeSet, repository.WorkFolder, settingsPath);

            ReviewTree(tree, run);
        }
        catch(Exception exception) when(!ReviewBoundary.PassesThrough(exception))
        {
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
    /// The steps in order: the files not looked at are counted; then the settings are read; then the files are judged, a
    /// file behind a link once and never through a link that leads outside the folder under review.
    /// </summary>
    private void ReviewTree(TreeUnderReview tree, ReviewRun run)
    {
        NoteFilesNotLookedAt(tree, run);
        var workFolder = tree.GivenSettingsPath == null ? tree.Repository.WorkFolder : null;

        if(_settings.RefusesOlderProgram(tree.SettingsPath(), run, workFolder))
            return;

        var toReview = _linkedFiles.ToJudge(tree, FilesToReview(tree.ChangeSet), run);

        if(toReview.Count == 0 && !tree.ChangesTheSettingsOfTheTree())
            return;

        // a settings file that is there is always read strictly, also when it is the only thing the push changes
        var settings = _settings.Load(tree.SettingsPath(), NeedsSettings(toReview), workFolder);

        var files = new ChangeSetFiles(tree, toReview, settings);

        SettingsInTree.NoteSharedRules(settings, run);
        try
        {
            if(run.ReviewsFolder)
            {
                // the files of code of a folder on command are judged together by the analysis of their language
                ReviewFolder(files, run);
            }
            else
            {
                // each file of code is judged by the analysis of its language
                ReviewEachFile(files, run);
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

    /// <summary>
    /// The changed files that no language owns: nothing reads them.
    /// </summary>
    private static void NoteFilesNotLookedAt(TreeUnderReview tree, ReviewRun run)
    {
        var count = 0;

        foreach(var file in tree.ChangeSet.Files)
        {
            if(file.Language == null)
                count++;
        }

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
    /// The files of the change set. They are read where they are, in the working folder, except the ones the working folder
    /// holds in another version than the tree under review: those are judged from the text git holds. The project of every
    /// file is read from the tree under review.
    /// </summary>
    private void ReviewEachFile(ChangeSetFiles files, ReviewRun run)
    {
        if(files.Settings == null)
            return;

        var differing = FindFilesDifferingInWorkFolder(files);

        // the projects of the files are read as the reviewed tree holds them, whichever copy of a file is judged
        run.ProjectStore = new GitTreeFileStore(_git, files.Tree.Repository, files.Tree.ChangeSet.Tree);
        try
        {
            ReviewFiles(files, differing, run);
        }
        finally
        {
            run.ProjectStore = null;
        }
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

    private void ReviewFiles(ChangeSetFiles files, HashSet<string> differing, ReviewRun run)
    {
        var settings = files.Settings;

        foreach(var file in files.Files)
        {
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

            var fileToReview = new FileToReview(file.Path, Path.Combine(files.Tree.Folder, file.Path)) { Change = file, TextFromGit = textFromGit };

            _fileReviewer.Review(fileToReview, settings.ActiveRules, run, files.Tree.Folder);
        }
    }
}