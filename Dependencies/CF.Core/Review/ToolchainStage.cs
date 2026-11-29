using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules.Settings;

namespace CF.Core.Review;

/// <summary>
/// Runs the toolchains of the languages on the private copy of a change set, and records what they answered.
/// </summary>
public sealed class ToolchainStage
{
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly IReviewLogs _reviewLogs;

    /// <summary>
    /// Creates the stage.
    /// </summary>
    /// <param name="languages">The languages whose toolchains can be run.</param>
    /// <param name="reviewLogs">The review log folder provider.</param>
    public ToolchainStage(IReadOnlyList<ILanguage> languages, IReviewLogs reviewLogs)
    {
        _languages = languages;
        _reviewLogs = reviewLogs;
    }

    /// <summary>
    /// What each language's toolchain has to look at in the change, judged on the private copy of the tree.
    /// </summary>
    internal List<ToolchainWork> FindWork(TreeUnderReview tree)
    {
        var work = new List<ToolchainWork>();
        var changed = new List<ChangedFile>();

        foreach(var file in tree.ChangeSet.Files)
        {
            // The settings file may live on a case-insensitive file system. A push of that file alone starts no build.
            if(!string.Equals(Path.GetFileName(file.Path), SettingsFileName.Default, StringComparison.OrdinalIgnoreCase))
                changed.Add(file);
        }

        foreach(var language in _languages)
        {
            var toolchain = language.Toolchain;

            if(toolchain == null)
                continue;

            var files = toolchain.FilesOfConcern(tree.Folder, changed);

            if(files.Count > 0)
                work.Add(new ToolchainWork(language, toolchain, files));
        }

        return work;
    }

    /// <summary>
    /// The changed files that no language owns and no toolchain looks at: nothing reads them.
    /// </summary>
    internal static int CountNotLookedAt(TreeUnderReview tree, IReadOnlyList<ToolchainWork> work)
    {
        var concerns = new HashSet<string>(StringComparer.Ordinal);

        foreach(var item in work)
        {
            foreach(var file in item.Files)
            {
                concerns.Add(file.Path);
            }
        }

        var count = 0;

        foreach(var file in tree.ChangeSet.Files)
        {
            if(file.Language == null && !concerns.Contains(file.Path))
                count++;
        }

        return count;
    }

    internal List<ToolchainOutcome> Run(TreeUnderReview tree, IReadOnlyList<ToolchainWork> work, bool needsAllAssemblyNames)
    {
        var outcomes = new List<ToolchainOutcome>();

        if(work.Count == 0)
            return outcomes;

        var logFolder = _reviewLogs.CreateFolder(tree.Repository);

        foreach(var item in work)
        {
            var request = new ToolchainRequest
            {
                Tree = tree.ChangeSet.Tree,
                TreeFolder = tree.Folder,
                LogFolder = logFolder,
                ChangedFiles = item.Files,
                IsWholeReview = tree.ChangeSet.IsWholeReview,
                NeedsAllAssemblyNames = needsAllAssemblyNames
            };

            outcomes.Add(new ToolchainOutcome(item, RunToolchain(item, request)));
        }

        return outcomes;
    }

    /// <summary>
    /// The failure boundary of a language's toolchain, drawn once for every language: a toolchain that throws gives a
    /// result that says the build could not be run, and the other toolchains still run.
    /// </summary>
    private static ToolchainResult RunToolchain(ToolchainWork item, ToolchainRequest request)
    {
        try
        {
            return item.Toolchain.Run(request);
        }
        catch(Exception exception) when(!ReviewBoundary.PassesThrough(exception))
        {
            var label = item.Language.Name + " build";
            var reason = "the build could not be run: " + ReviewBoundary.MessageOf(exception);
            var coverage = new List<Coverage> { new Coverage(label, CoverageStatus.Failed, reason, CoverageKind.Build) };
            var meaning = MeaningAnswers.Missing(item.Language.Id, $"{label}: {reason}");

            return new ToolchainResult
            {
                Findings = new List<Finding>(),
                Coverage = coverage,
                Notes = new List<string>(),
                Meaning = meaning,
                Readings = new List<FileReading>()
            };
        }
    }

    /// <summary>
    /// Every way the build compiles a changed file, from all the toolchains.
    /// </summary>
    internal static IReadOnlyList<FileReading> ReadingsOf(IReadOnlyList<ToolchainOutcome> outcomes)
    {
        var readings = new List<FileReading>();

        foreach(var outcome in outcomes)
        {
            readings.AddRange(outcome.Result.Readings);
        }

        return readings;
    }

    /// <summary>
    /// Adds what the toolchains found and covered to the run, and returns what the build said about the meaning of the
    /// code.
    /// </summary>
    internal static List<LanguageAnswers> Record(IReadOnlyList<ToolchainOutcome> outcomes, ChangeSet changeSet, ReviewRun run)
    {
        var answers = new List<LanguageAnswers>();

        foreach(var outcome in outcomes)
        {
            foreach(var note in outcome.Result.Notes)
            {
                run.AddNote(note);
            }

            foreach(var entry in outcome.Result.Coverage)
            {
                run.AddCoverage(entry);
            }

            run.AddFindings(ReachFilter.Keep(outcome.Result.Findings, changeSet.Files));
            answers.Add(new LanguageAnswers(outcome.Work.Language, outcome.Result.Meaning));
        }

        return answers;
    }
}