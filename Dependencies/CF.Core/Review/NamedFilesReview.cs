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
/// the review is incomplete.
/// </remarks>
public sealed class NamedFilesReview
{
    private readonly IClock _clock;
    private readonly SettingsInTree _settings;
    private readonly FileReviewer _fileReviewer;

    /// <summary>
    /// Creates the review.
    /// </summary>
    /// <param name="clock">The clock used to measure the review.</param>
    /// <param name="settings">The reader for the review settings.</param>
    /// <param name="fileReviewer">The reviewer for each named file.</param>
    public NamedFilesReview(IClock clock, SettingsInTree settings, FileReviewer fileReviewer)
    {
        _clock = clock;
        _settings = settings;
        _fileReviewer = fileReviewer;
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

        foreach(var file in files)
        {
            ReviewOne(file, settings.ActiveRules, run, repositoryFolder);
        }

        if(!quick)
            StructureReview.ReportUnsupported(settings.Structure, run);

        run.ApplyPolicies(settings.Strictness, activeRules: settings.ActiveRules);

        return run.ToResult(_clock.Now - started);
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