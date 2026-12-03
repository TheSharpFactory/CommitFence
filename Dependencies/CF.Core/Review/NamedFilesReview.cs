using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// Reviews named files against the rules of a settings file, as they lie in a folder.
/// </summary>
/// <remarks>
/// Each file of code of a language that has an analysis is judged by it, from the file alone, as in a review of staged
/// files; the rules such a file cannot answer are not judged, and not listed. The structure rules this version does not
/// judge are reported as not run, unless the review is quick. A file that holds conditional sections is read in part, so
/// the review is incomplete. A file below the folder of the settings file that lies behind a link is judged under its own
/// path, and not at all when the link leads outside that folder; a file named twice is judged once.
/// </remarks>
public sealed class NamedFilesReview
{
    private readonly IClock _clock;
    private readonly SettingsInTree _settings;
    private readonly FileReviewer _fileReviewer;
    private readonly IFileSystem _fileSystem;

    /// <summary>
    /// Creates the review, which takes no file for one behind a link.
    /// </summary>
    /// <param name="clock">The clock used to measure the review.</param>
    /// <param name="settings">The reader for the review settings.</param>
    /// <param name="fileReviewer">The reviewer for each named file.</param>
    public NamedFilesReview(IClock clock, SettingsInTree settings, FileReviewer fileReviewer)
        : this(clock, settings, fileReviewer, null)
    {
    }

    /// <summary>
    /// Creates the review.
    /// </summary>
    /// <param name="clock">The clock used to measure the review.</param>
    /// <param name="settings">The reader for the review settings.</param>
    /// <param name="fileReviewer">The reviewer for each named file.</param>
    /// <param name="fileSystem">Says which named files lie behind a symbolic link or a junction.</param>
    public NamedFilesReview(IClock clock, SettingsInTree settings, FileReviewer fileReviewer, IFileSystem fileSystem)
    {
        _clock = clock;
        _settings = settings;
        _fileReviewer = fileReviewer;
        _fileSystem = fileSystem;
    }

    /// <summary>
    /// Reviews the files. A file that cannot be read, or does not parse, makes the result incomplete.
    /// </summary>
    /// <param name="settingsPath">The path of the settings file.</param>
    /// <param name="files">The named files to review.</param>
    /// <param name="quick">Whether the review was asked quick.</param>
    /// <returns>The findings, coverage and outcome of the review.</returns>
    /// <exception cref="Rules.Settings.SettingsException">The settings file is missing or wrong.</exception>
    public ReviewResult Review(string settingsPath, IReadOnlyList<FileToReview> files, bool quick = false)
    {
        var started = _clock.Now;
        var run = new ReviewRun(quick);

        if(_settings.RefusesOlderProgram(settingsPath, run))
            return run.ToResult(_clock.Now - started);

        var settings = _settings.Read(settingsPath);

        SettingsInTree.NoteSharedRules(settings, run);

        // the folder of the settings file is the repository's folder: a file's project is looked for no higher than there
        var repositoryFolder = Path.GetDirectoryName(Path.GetFullPath(settingsPath));

        foreach(var file in FilesToJudge(files, repositoryFolder, run))
        {
            ReviewOne(file, settings.ActiveRules, run, repositoryFolder);
        }

        if(!quick)
            StructureReview.ReportUnsupported(settings.Structure, run);

        run.ApplyPolicies(settings.Strictness, activeRules: settings.ActiveRules);

        return run.ToResult(_clock.Now - started);
    }

    /// <summary>
    /// The files to judge, each once: a file behind a link that ends inside the folder of the settings file under its own
    /// path; a file behind a link that leads outside it, or whose end cannot be read, is said as not judged. A file named
    /// outside that folder is judged as it was named.
    /// </summary>
    private List<FileToReview> FilesToJudge(IReadOnlyList<FileToReview> files, string repositoryFolder, ReviewRun run)
    {
        var answers = FollowLinks(files, repositoryFolder);
        var judged = new List<FileToReview>(files.Count);
        var judgedPaths = new HashSet<string>(LinkedFiles.PathComparer());
        var reachedThroughLink = new HashSet<string>(LinkedFiles.PathComparer());
        var leftOut = false;

        for(var i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var answer = answers[i];

            if(answer.Kind == LinkKind.Outside || answer.Kind == LinkKind.Unknown)
            {
                run.AddCoverage(file.ReportedPath.Replace('\\', '/'), CoverageStatus.Failed, LinkedFiles.NotJudgedReason(answer.Kind, answer.Link));
                continue;
            }

            var toJudge = answer.Kind == LinkKind.Inside ? UnderItsOwnPath(file, answer, repositoryFolder) : file;
            var key = Path.GetFullPath(toJudge.ReadPath);
            var throughLink = answer.Kind == LinkKind.Inside;

            if(judgedPaths.Add(key))
            {
                judged.Add(toJudge);

                if(throughLink)
                    reachedThroughLink.Add(key);

                continue;
            }

            // the same file named twice, once through a link or not, is judged once
            if(throughLink || reachedThroughLink.Contains(key))
                leftOut = true;
        }

        if(leftOut)
            run.AddNote(LinkedFiles.JudgedOnceNote);

        return judged;
    }

    private IReadOnlyList<LinkedPath> FollowLinks(IReadOnlyList<FileToReview> files, string repositoryFolder)
    {
        var paths = new List<string>(files.Count);

        foreach(var file in files)
        {
            paths.Add(Path.GetFullPath(file.ReadPath));
        }

        // a path that does not lie below the folder is answered as passing through no link, and nothing of it is read
        if(_fileSystem != null)
            return _fileSystem.FollowLinks(repositoryFolder, paths);

        var plain = new List<LinkedPath>(paths.Count);

        foreach(var path in paths)
        {
            plain.Add(LinkedPath.Plain(path));
        }

        return plain;
    }

    private static FileToReview UnderItsOwnPath(FileToReview file, LinkedPath answer, string repositoryFolder)
    {
        return new FileToReview(answer.RealPath, Path.Combine(repositoryFolder, answer.RealPath))
        {
            Change = file.Change,
            TextFromGit = file.TextFromGit
        };
    }

    private void ReviewOne(FileToReview file, IReadOnlyList<RuleDefinition> rules, ReviewRun run, string repositoryFolder)
    {
        try
        {
            _fileReviewer.Review(file, rules, run, repositoryFolder);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            run.AddCoverage(file.ReportedPath.Replace('\\', '/'), CoverageStatus.Failed, FailureText.Describe(exception));
        }
    }
}