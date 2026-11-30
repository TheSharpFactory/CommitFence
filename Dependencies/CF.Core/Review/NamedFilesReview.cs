using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Structure;

namespace CF.Core.Review;

/// <summary>
/// Reviews named files against the rules of a settings file, as they lie in a folder.
/// </summary>
/// <remarks>
/// Nothing is built, so the structure rules are reported as not run, unless the review is quick. Each file of code of a
/// language that has an analysis is judged by it, from the file alone, as in a review of staged files without a build: the
/// rules such a file cannot answer are reported as not run. A file that holds conditional sections is read in part, so the
/// review is incomplete.
/// </remarks>
public sealed class NamedFilesReview
{
    private readonly IClock _clock;
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly SettingsInTree _settings;
    private readonly FileReviewer _fileReviewer;

    /// <summary>
    /// Creates the review.
    /// </summary>
    /// <param name="clock">The clock used to measure the review.</param>
    /// <param name="languages">The languages available to the review.</param>
    /// <param name="settings">The reader for the review settings.</param>
    /// <param name="fileReviewer">The reviewer for each named file.</param>
    public NamedFilesReview(IClock clock, IReadOnlyList<ILanguage> languages, SettingsInTree settings, FileReviewer fileReviewer)
    {
        _clock = clock;
        _languages = languages;
        _settings = settings;
        _fileReviewer = fileReviewer;
    }

    /// <summary>
    /// Reviews the files. A file that cannot be read, or does not parse, makes the result incomplete.
    /// </summary>
    /// <param name="settingsPath">The path of the settings file.</param>
    /// <param name="files">The named files to review.</param>
    /// <param name="quick">Whether to omit the checks that require a build.</param>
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

        foreach(var file in files)
        {
            ReviewOne(file.ForReviewWithoutBuild(), settings.ActiveRules, run);
        }

        if(!quick)
            ReportNotRun(settings, run);

        run.ApplyPolicies(settings.Strictness, activeRules: settings.ActiveRules);

        return run.ToResult(_clock.Now - started);
    }

    private void ReviewOne(FileToReview file, IReadOnlyList<RuleDefinition> rules, ReviewRun run)
    {
        try
        {
            _fileReviewer.Review(file, rules, run);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            run.AddCoverage(file.ReportedPath.Replace('\\', '/'), CoverageStatus.Failed, FailureText.Describe(exception));
        }
    }

    /// <summary>
    /// A language with an analysis judges its code rules from the files themselves: only the rules a file judged on its
    /// own cannot answer are named. The rules of a language with none that need meaning are named whole.
    /// </summary>
    private void ReportNotRun(RuleSettings settings, ReviewRun run)
    {
        var withoutAnalysis = new List<ILanguage>();

        foreach(var language in _languages)
        {
            var analysis = _fileReviewer.AnalysisOf(language);

            if(analysis == null)
            {
                withoutAnalysis.Add(language);
            }
            else
            {
                ReportNotJudgedAlone(settings.ActiveRules, analysis, run);
            }
        }

        MeaningRulePass.ReportNotRun(settings.ActiveRules, withoutAnalysis, "it needs what the compiler knows about the code, and a review of named files does not build", run);
        if(!settings.Structure.IsEmpty)
            run.AddNotRun(StructureRuleInfo.LayerDirectionId, "the layer directions compare the tree before a push with the tree after it, and a review of named files has neither");

        StructureReview.ReportUnsupported(settings.Structure, run);
        AdviseHowToRunThem(run);
    }

    private static void ReportNotJudgedAlone(IReadOnlyList<RuleDefinition> rules, ICodeAnalysis analysis, ReviewRun run)
    {
        foreach(var rule in rules)
        {
            if(string.CompareOrdinal(rule.Language, analysis.LanguageId) != 0)
                continue;

            var reason = analysis.WhyNotJudgedAlone(rule);

            if(reason != null)
                run.AddNotRun(rule.Id, reason);
        }
    }

    private static void AdviseHowToRunThem(ReviewRun run)
    {
        var count = run.CountNotRun();

        if(count == 0)
            return;

        var rules = count == 1 ? "1 rule needs" : $"{count} rules need";
        var theyWereNotRun = count == 1 ? "it was not run" : "they were not run";

        run.AddAdvice($"{rules} a build, and a review of named files does not run a build, so {theyWereNotRun}: commitfence review --staged or a push runs {(count == 1 ? "it" : "them")}.");
    }
}