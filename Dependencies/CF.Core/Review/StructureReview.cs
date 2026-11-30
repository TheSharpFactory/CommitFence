using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Structure;

namespace CF.Core.Review;

/// <summary>
/// Judges the structure rules of a change set:
/// the layer directions on the tree before the change and on the tree after it, and reports the violations that are
/// new.
/// </summary>
/// <remarks>
/// A change that starts from nothing (a whole review, or the first push of a repository) has no tree before, so
/// nothing is already known and no tree before is moved to or built; a whole review reports the violations whose file
/// lies under its target.
/// A violation that was already there is not reported. If the structure rules themselves changed in the push, both
/// trees are judged by the new rules and the summary says so. When the answers for either tree are missing or
/// incomplete, the rule is reported as not run and the review is incomplete.
/// </remarks>
public sealed class StructureReview
{
    private static string UnsupportedReason { get; } = "this version does not judge it yet";

    private readonly IGit _git;
    private readonly ISnapshotStore _snapshots;
    private readonly IReviewLogs _reviewLogs;
    private readonly SettingsFile _settingsFile;

    /// <summary>
    /// Creates the review.
    /// </summary>
    /// <param name="git">The git reader for the reviewed repository.</param>
    /// <param name="snapshots">The private copies of reviewed trees.</param>
    /// <param name="reviewLogs">The log folder provider for builds.</param>
    /// <param name="settingsFile">The reader for structure rules in the settings file.</param>
    public StructureReview(IGit git, ISnapshotStore snapshots, IReviewLogs reviewLogs, SettingsFile settingsFile)
    {
        _git = git;
        _snapshots = snapshots;
        _reviewLogs = reviewLogs;
        _settingsFile = settingsFile;
    }

    internal void Run(TreeUnderReview tree, RuleSettings settings, IReadOnlyList<LanguageAnswers> afterAnswers, ReviewRun run)
    {
        ReportUnsupported(settings.Structure, run);
        if(settings.Structure.IsEmpty)
            return;

        NoteChangedRules(tree, settings, run);
        foreach(var after in afterAnswers)
        {
            if(after.Language.Meaning == null)
                continue;

            if(RunLanguage(tree, settings.Structure, after, run))
            {
                run.MarkStructureJudged();
            }
            else
            {
                run.MarkStructureIncomplete();
            }
        }
    }

    internal static void ReportUnsupported(StructureRules rules, ReviewRun run)
    {
        if(rules.References != null && rules.References.Count > 0)
            run.AddNotRun("structure references", UnsupportedReason);

        if(rules.Layout != null && rules.Layout.Count > 0)
            run.AddNotRun("structure layout", UnsupportedReason);

        if(rules.Directions.NoCycles == true)
            run.AddNotRun("structure noCycles", UnsupportedReason);
    }

    /// <summary>
    /// One flow for every change set. What differs is what is already known (the violations of the tree before; nothing
    /// when the change starts from nothing) and which violations are in scope (all of a change; in a whole review those
    /// of the files of the change set).
    /// </summary>
    private bool RunLanguage(TreeUnderReview tree, StructureRules rules, LanguageAnswers after, ReviewRun run)
    {
        var changeSet = tree.ChangeSet;

        var failedBuild = FailedBuildReason.Describe(after.Answers);

        if(failedBuild != null)
        {
            run.AddNotRunForFailedBuild(StructureRuleInfo.LayerDirectionId, failedBuild);
            return false;
        }

        if(!after.Answers.IsComplete)
        {
            run.AddNotRun(StructureRuleInfo.LayerDirectionId, $"the build did not answer completely for {changeSet.NameOfTreeAfter()}: " + after.Answers.Gaps[0]);
            return false;
        }

        var judge = new StructureJudge(rules);
        var known = FindKnownViolations(tree, judge, after, run);

        if(known == null)
            return false;

        var previousPaths = PreviousPaths(changeSet);
        var made = new List<StructureViolation>();

        foreach(var violation in judge.Judge(after.Answers))
        {
            if(!IsKnown(violation, known, previousPaths) && IsInScope(changeSet, violation.Use.File))
                made.Add(violation);
        }

        StableSort.Sort(made, ComparePlaces);

        foreach(var violation in made)
        {
            run.AddStructureFinding(violation);
        }

        var unplaced = new List<MeaningUse>();

        foreach(var use in judge.FindUnplaced(after.Answers))
        {
            if(IsInScope(changeSet, use.File))
                unplaced.Add(use);
        }

        foreach(var use in unplaced)
        {
            run.AddNotRun(StructureRuleInfo.LayerDirectionId, DescribeUnplaced(use));
        }

        return unplaced.Count == 0;
    }

    private static Dictionary<string, string> PreviousPaths(ChangeSet changeSet)
    {
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach(var file in changeSet.Files)
        {
            if(file.PreviousPath != null)
                paths.Add(file.Path, file.PreviousPath);
        }

        return paths;
    }

    private static int ComparePlaces(StructureViolation left, StructureViolation right)
    {
        var byLine = left.Place.Line.CompareTo(right.Place.Line);

        if(byLine != 0)
            return byLine;

        return left.Place.Column.CompareTo(right.Place.Column);
    }

    private static bool IsKnown(StructureViolation violation, HashSet<string> known, Dictionary<string, string> previousPaths)
    {
        return previousPaths.TryGetValue(violation.Use.File, out var previous)
            ? known.Contains(violation.IdentityInFile(previous))
            : known.Contains(violation.Identity);
    }

    /// <summary>
    /// The identities of the violations the tree before already had, or nothing when they cannot be told (the rule is
    /// then reported as not run). A change that starts from the empty tree has nothing already known, and no tree is
    /// built for it.
    /// </summary>
    private HashSet<string> FindKnownViolations(TreeUnderReview tree, StructureJudge judge, LanguageAnswers after, ReviewRun run)
    {
        if(StartsFromNothing(tree.Repository, tree.ChangeSet))
            return new HashSet<string>(StringComparer.Ordinal);

        var before = CollectBefore(tree.Repository, tree.ChangeSet, after, run);

        if(!before.IsComplete)
        {
            run.AddNotRun(StructureRuleInfo.LayerDirectionId, "the tree before the push could not be answered, so what the push made worse cannot be told: " + before.Gaps[0]);
            return null;
        }

        var known = new HashSet<string>(StringComparer.Ordinal);

        foreach(var violation in judge.Judge(before))
        {
            known.Add(violation.Identity);
        }

        return known;
    }

    /// <summary>
    /// A change reports every violation it made worse, wherever its file lies; a whole review reports those of the
    /// files it reviews.
    /// </summary>
    private static bool IsInScope(ChangeSet changeSet, string path)
    {
        return !changeSet.IsWholeReview || ReachFilter.Holds(changeSet, path);
    }

    private static string DescribeUnplaced(MeaningUse use)
    {
        var member = use.Member.Length == 0 ? "outside any member" : "in " + use.Member;

        return $"{use.File} ({member}) uses {use.UsedType} of {use.UsedAssembly}, a project this review did not compile, so the file of that type is unknown and the module it belongs to cannot be told while modules are named by folder";
    }

    private MeaningAnswers CollectBefore(RepositoryLocation repository, ChangeSet changeSet, LanguageAnswers after, ReviewRun run)
    {
        try
        {
            return CollectInBeforeTree(repository, changeSet, after, run);
        }
        catch(Exception exception) when(ReviewBoundary.IsExpected(exception))
        {
            return MeaningAnswers.Missing(after.Language.Id, exception.Message);
        }
    }

    private MeaningAnswers CollectInBeforeTree(RepositoryLocation repository, ChangeSet changeSet, LanguageAnswers after, ReviewRun run)
    {
        try
        {
            var folder = _snapshots.MoveTo(repository, changeSet.BeforeTree);
            var logs = _reviewLogs.CreateFolder(repository);

            return CollectFromLanguage(after.Language, new MeaningRequest(changeSet.BeforeTree, folder, logs, after.Answers.Parts));
        }
        finally
        {
            // the private copy holds the tree under review when a review ends, whatever became of the tree before
            MoveBackToTreeUnderReview(repository, changeSet, run);
        }
    }

    /// <summary>
    /// The failure boundary of a language's meaning source, drawn once for every language: a source that throws gives
    /// answers with a gap that says the tree could not be built.
    /// </summary>
    private static MeaningAnswers CollectFromLanguage(ILanguage language, MeaningRequest request)
    {
        try
        {
            return language.Meaning.Collect(request);
        }
        catch(Exception exception) when(!ReviewBoundary.PassesThrough(exception))
        {
            return MeaningAnswers.Missing(language.Id, "the tree could not be built: " + ReviewBoundary.MessageOf(exception));
        }
    }

    private void MoveBackToTreeUnderReview(RepositoryLocation repository, ChangeSet changeSet, ReviewRun run)
    {
        try
        {
            _snapshots.MoveTo(repository, changeSet.Tree);
        }
        catch(Exception exception) when(ReviewBoundary.IsExpected(exception))
        {
            // a failure here must not replace the error that is already on its way, so it is told as a gap of the
            // review
            run.AddCoverage(new Coverage("the private copy", CoverageStatus.Failed, "it could not be moved back to the tree under review, so what it holds cannot be trusted: " + exception.Message, CoverageKind.Build));
        }
    }

    /// <summary>
    /// Whether the tree before is git's empty tree: a first push, or a whole review. There is then nothing to compare
    /// with.
    /// </summary>
    private bool StartsFromNothing(RepositoryLocation repository, ChangeSet changeSet)
    {
        return string.CompareOrdinal(changeSet.BeforeTree, _git.EmptyTree(repository)) == 0;
    }

    private void NoteChangedRules(TreeUnderReview tree, RuleSettings settings, ReviewRun run)
    {
        if(tree.GivenSettingsPath != null || !ChangesSettingsFile(tree.ChangeSet))
            return;

        if(StartsFromNothing(tree.Repository, tree.ChangeSet))
            return;

        if(!AreSameRules(tree.Repository, tree.ChangeSet, settings.Structure))
            run.AddNote("The structure rules changed in this push, so the tree before and the tree after were both judged by the new rules.");
    }

    private static bool ChangesSettingsFile(ChangeSet changeSet)
    {
        foreach(var path in changeSet.RuleFilesChanged)
        {
            // The file system can ignore case when opening the settings file.
            if(string.Equals(path, TreeUnderReview.DefaultSettingsFile, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private bool AreSameRules(RepositoryLocation repository, ChangeSet changeSet, StructureRules after)
    {
        var text = _git.ReadFile(repository, changeSet.BeforeTree, TreeUnderReview.DefaultSettingsFile);

        if(text == null)
            return false;

        try
        {
            return string.CompareOrdinal(_settingsFile.Parse(text).Structure.Describe(), after.Describe()) == 0;
        }
        catch(SettingsException)
        {
            return false;
        }
    }
}