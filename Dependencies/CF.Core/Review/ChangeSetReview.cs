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
    private readonly TextDiffRetry _textDiffRetry;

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
        _textDiffRetry = new TextDiffRetry(parts.Git);
    }

    internal void Review(RepositoryLocation repository, ChangeSet changeSet, string settingsPath, ReviewRun run)
    {
        run.AddNote(changeSet.Note);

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
    /// The note that says how many files a review left out because their folder is excluded, by its name or by the settings.
    /// </summary>
    /// <param name="count">How many files were left out.</param>
    /// <returns>The sentence for that many files.</returns>
    internal static string DescribeExcluded(int count)
    {
        return $"{count} {(count == 1 ? "file" : "files")} excluded by folder settings.";
    }

    /// <summary>
    /// The steps in order: a change to nothing but files in the built-in folders has nothing to judge; a settings file that is
    /// there is read first, strictly, and the folders it leaves out are dropped with the built-in ones from the files git lists
    /// before any of them is named, counted, read again as text, followed through a link or opened;
    /// then the files are judged, a file behind a link once and never through a link that leads outside the folder under
    /// review. A file reached through a link whose real path lies in a folder left out is not judged either, and nothing is
    /// when the target of a whole review was named in a built-in folder, wherever a link there leads.
    /// </summary>
    private void ReviewTree(TreeUnderReview tree, ReviewRun run)
    {
        var workFolder = tree.GivenSettingsPath == null ? tree.Repository.WorkFolder : null;

        if(RefusesOlderProgram(tree, run, workFolder))
            return;

        var builtIn = ExclusionsOf(tree, null);

        if(HasNothingToJudge(tree, builtIn, run))
        {
            NoteChangedFiles(tree, builtIn, run);
            return;
        }

        var present = SettingsThatArePresent(tree, workFolder);
        var exclusions = ExclusionsOf(tree, present);

        if(LeadsOutOfABuiltInFolder(tree, builtIn))
        {
            run.AddNote(DescribeExcludedTarget(tree.ChangeSet.Files.Count));
            return;
        }

        NoteChangedFiles(tree, exclusions, run);

        // the lines come before the links: two entries of one file are told apart by the lines the change touched
        var files = _textDiffRetry.WithTouchedLines(tree.Repository, tree.ChangeSet, FilesToReview(tree.ChangeSet, exclusions));
        var toReview = _linkedFiles.ToJudge(tree, files, run, exclusions);

        if(toReview.Count == 0 && !tree.ChangesTheSettingsOfTheTree())
            return;

        // a settings file that is missing is required only when a file that is left needs one
        var settings = present != null ? present : _settings.Load(tree.SettingsPath(), NeedsSettings(toReview), workFolder);

        JudgeTree(new ChangeSetFiles(tree, toReview, settings) { Exclusions = exclusions }, run);
    }

    private static string DescribeExcludedTarget(int count)
    {
        return $"{count} {(count == 1 ? "file" : "files")} excluded: the target was named by a path in a .git, bin or obj folder.";
    }

    /// <summary>
    /// Whether the target of a whole review was named in a built-in folder and a link led from there to a folder that is in
    /// none. Both the path as it was spelled and the one git knows it by are looked at, because git names a current folder that
    /// is a link by its target.
    /// </summary>
    private static bool LeadsOutOfABuiltInFolder(TreeUnderReview tree, FolderExclusions builtIn)
    {
        var target = tree.ChangeSet.LinkedTarget;
        var top = tree.Repository.WorkFolder;

        if(target == null || builtIn.ExcludesFolder(Path.GetFullPath(tree.ChangeSet.WholeFolder, top)))
            return false;

        return builtIn.ExcludesFolder(target) || builtIn.ExcludesFolder(Path.GetFullPath(tree.Repository.PathOf(target), top));
    }

    /// <summary>
    /// Whether a change holds no file of code outside the built-in folders, leaves the settings alone and names no rule file
    /// that a folder the settings leave out could hold: its settings are then not read. The review of a whole folder always
    /// reads them.
    /// </summary>
    private static bool HasNothingToJudge(TreeUnderReview tree, FolderExclusions builtIn, ReviewRun run)
    {
        if(run.ReviewsFolder || tree.ChangesTheSettingsOfTheTree())
            return false;

        foreach(var ruleFile in tree.ChangeSet.RuleFilesChanged)
        {
            // a rule file at the top of the repository is in no folder, so no settings can leave it out
            if(ruleFile.Contains('/') && !builtIn.ExcludesFile(ruleFile))
                return false;
        }

        foreach(var file in tree.ChangeSet.Files)
        {
            if(IsToReview(file, builtIn))
                return false;
        }

        return true;
    }

    /// <summary>
    /// The refusal of an older program, before the settings are read. The folders the settings leave out are not known when it
    /// refuses, or when a shared file is missing, so only the files of the built-in folders are left out of the notes then.
    /// </summary>
    private bool RefusesOlderProgram(TreeUnderReview tree, ReviewRun run, string workFolder)
    {
        var refused = true;

        try
        {
            refused = _settings.RefusesOlderProgram(tree.SettingsPath(), run, workFolder);
        }
        finally
        {
            if(refused)
                NoteChangedFiles(tree, ExclusionsOf(tree, null), run);
        }

        return refused;
    }

    /// <summary>
    /// The settings of the tree when the file is there, read strictly; nothing when it is missing or git lists no file.
    /// </summary>
    private RuleSettings SettingsThatArePresent(TreeUnderReview tree, string workFolder)
    {
        if(tree.ChangeSet.Files.Count == 0)
            return null;

        return _settings.Load(tree.SettingsPath(), false, workFolder);
    }

    // without settings the built-in folders alone are left out
    private static FolderExclusions ExclusionsOf(TreeUnderReview tree, RuleSettings settings)
    {
        var patterns = settings == null ? Array.Empty<string>() : settings.ExcludeFolders;

        return new FolderExclusions(tree.Repository.WorkFolder, patterns);
    }

    private void JudgeTree(ChangeSetFiles files, ReviewRun run)
    {
        var settings = files.Settings;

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

    private static List<ChangedFile> FilesToReview(ChangeSet changeSet, FolderExclusions exclusions)
    {
        var files = new List<ChangedFile>();

        foreach(var file in changeSet.Files)
        {
            if(IsToReview(file, exclusions))
                files.Add(file);
        }

        return files;
    }

    private static bool IsToReview(ChangedFile file, FolderExclusions exclusions)
    {
        return file.Language != null && file.Status != ChangeStatus.Deleted && !exclusions.ExcludesFile(file.Path);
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

    private static void NoteChangedFiles(TreeUnderReview tree, FolderExclusions exclusions, ReviewRun run)
    {
        NoteRuleFilesChanged(tree.ChangeSet, exclusions, run);
        NoteFilesNotLookedAt(tree, exclusions, run);
    }

    /// <summary>
    /// The rule files the change touched, outside the folders left out.
    /// </summary>
    private static void NoteRuleFilesChanged(ChangeSet changeSet, FolderExclusions exclusions, ReviewRun run)
    {
        var named = new List<string>();

        foreach(var path in changeSet.RuleFilesChanged)
        {
            if(!exclusions.ExcludesFile(path))
                named.Add(path);
        }

        if(named.Count > 0)
            run.AddNote("Rule files changed: " + string.Join(", ", named) + ".");
    }

    /// <summary>
    /// The changed files that no language owns, outside the folders left out: nothing reads them. The files of any language in
    /// the folders left out are counted apart, from the path git gives alone; a deleted file has nothing to leave out.
    /// </summary>
    private static void NoteFilesNotLookedAt(TreeUnderReview tree, FolderExclusions exclusions, ReviewRun run)
    {
        var count = 0;
        var excluded = 0;

        foreach(var file in tree.ChangeSet.Files)
        {
            if(exclusions.ExcludesFile(file.Path))
            {
                if(file.Status != ChangeStatus.Deleted)
                    excluded++;
            }
            else if(file.Language == null)
            {
                count++;
            }
        }

        if(count > 0)
            run.AddNote($"{count} {tree.ChangeSet.NameOfFiles(count)} of no known language {(count == 1 ? "was" : "were")} not looked at.");

        if(excluded > 0)
            run.AddNote(DescribeExcluded(excluded));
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
            Run = run,
            Exclusions = files.Exclusions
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