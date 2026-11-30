using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// Reviews what a push, the staged content or a range changes in a repository: finds the repository, takes the program's
/// lock and the review lock, resolves the scope into change sets and reviews each.
/// </summary>
/// <remarks>
/// When the scope cannot be established the result is incomplete, never a pass.
/// </remarks>
public sealed class TreeReview
{
    private static string DefaultRemote { get; } = "origin";

    private readonly IClock _clock;
    private readonly IGit _git;
    private readonly IReviewLock _reviewLock;
    private readonly IProgramLock _programLock;
    private readonly ChangeResolver _changeResolver;
    private readonly ChangeSetReview _changeSetReview;
    private readonly IStructureJudgments _structureJudgments;
    private readonly IReviewHistory _history;

    /// <summary>
    /// Creates the review.
    /// </summary>
    /// <param name="parts">The repository, settings, history and change set review the review works with.</param>
    public TreeReview(TreeReviewParts parts)
    {
        _clock = parts.Clock;
        _git = parts.Git;
        _reviewLock = parts.ReviewLock;
        _programLock = parts.ProgramLock;
        _changeResolver = parts.ChangeResolver;
        _changeSetReview = parts.ChangeSetReview;
        _structureJudgments = parts.StructureJudgments;
        _history = parts.History;
    }

    /// <summary>
    /// Reviews the change in the repository the folder belongs to. The settings file is read from the reviewed tree
    /// (from the working folder for a review that makes no build) unless a path is given.
    /// </summary>
    /// <param name="folder">The folder used to locate the repository.</param>
    /// <param name="scope">The push, staged content or range to review.</param>
    /// <param name="settingsPath">The settings path to use, or null to read it from the tree.</param>
    /// <returns>The findings, coverage and outcome of the review.</returns>
    /// <exception cref="Rules.Settings.SettingsException">The settings file is missing or wrong.</exception>
    public ReviewResult Review(string folder, ReviewScope scope, string settingsPath)
    {
        var started = _clock.Now;

        try
        {
            var repository = _git.FindRepository(folder);

            if(repository == null)
                return CreateIncompleteResult("the current folder is not inside a git repository", started);

            // an update of the program waits for this review: the lock is held for as long as the review runs
            using(_programLock.HoldForReview())
            {
                var request = new TreeReviewRequest(repository, scope, settingsPath, started);

                // a review without a build moves no private copy, so it has nothing to hold
                if(MakesNoBuild(scope))
                    return FinishLocked(request);

                using(_reviewLock.Acquire(repository))
                {
                    return FinishLocked(request);
                }
            }
        }
        catch(Exception exception) when(exception is ScopeException || exception is GitException || exception is TimeoutException)
        {
            return CreateIncompleteResult(FailureText.Describe(exception), started);
        }
    }

    private ReviewResult FinishLocked(TreeReviewRequest request)
    {
        var scope = request.Scope;
        var run = new ReviewRun(scope.Quick, ReviewsWholeFolder(scope), ReviewsChangeWithoutBuild(scope));
        var result = (ReviewResult)null;
        var ended = default(DateTimeOffset);

        try
        {
            result = ReviewLocked(request, run, out ended);
        }
        catch(Exception exception) when(exception is ScopeException || exception is GitException || exception is TimeoutException)
        {
            ended = _clock.Now;
            result = CreateIncompleteResult(FailureText.Describe(exception), request.Started, ended);
        }

        if(scope.Kind == ScopeKind.Push && scope.RecordsHistory && _history != null)
            Record(request, result, ended, !scope.Quick);

        return result;
    }

    /// <summary>
    /// A folder on command is judged where it lies, with no build: that is decided by the kind of the scope, never by the
    /// shape of a change set.
    /// </summary>
    private static bool ReviewsWholeFolder(ReviewScope scope)
    {
        return scope.Kind == ScopeKind.WholeFolder;
    }

    /// <summary>
    /// The staged changes and a range of commits are judged where they lie, with no build, whether or not the review was
    /// asked quick: decided by the kind of the scope as well. A push still builds.
    /// </summary>
    private static bool ReviewsChangeWithoutBuild(ReviewScope scope)
    {
        return scope.Kind == ScopeKind.Staged || scope.Kind == ScopeKind.Range;
    }

    private static bool MakesNoBuild(ReviewScope scope)
    {
        return scope.Quick || ReviewsWholeFolder(scope) || ReviewsChangeWithoutBuild(scope);
    }

    private void Record(TreeReviewRequest request, ReviewResult result, DateTimeOffset ended, bool full)
    {
        try
        {
            var files = CountReviewedFiles(result.Coverage);
            var counts = new List<RecordedRuleCount>();

            foreach(var count in result.CountByRule())
            {
                counts.Add(new RecordedRuleCount(count.RuleId, count.Count));
            }

            var outcome = OutcomeForHistory(result);

            var record = new ReviewRecord
            {
                Format = ReviewRecord.CurrentFormat,
                EndedAt = ended.ToUniversalTime(),
                Source = request.Scope.Source,
                Outcome = outcome,
                DurationMilliseconds = Math.Max(0, (long)result.Duration.TotalMilliseconds),
                Full = full,
                FilesReviewed = files,
                Findings = counts
            };

            _history.Append(request.Repository, record);
        }
        catch(Exception)
        {
            // Storage failure must never change the finished result of a push review.
        }
    }

    private static int CountReviewedFiles(IReadOnlyList<Coverage> coverage)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);

        foreach(var entry in coverage)
        {
            if(entry.Kind == CoverageKind.File && entry.Status == CoverageStatus.Reviewed)
                paths.Add(entry.What);
        }

        return paths.Count;
    }

    private static RecordedReviewOutcome OutcomeForHistory(ReviewResult result)
    {
        switch(result.Outcome)
        {
            case ReviewOutcome.Clean:
                return RecordedReviewOutcome.Clean;
            case ReviewOutcome.Warned:
                return RecordedReviewOutcome.Warned;
            case ReviewOutcome.Blocked:
                return RecordedReviewOutcome.Blocked;
            case ReviewOutcome.Incomplete:
                return RecordedReviewOutcome.Incomplete;
            default:
                throw new ArgumentOutOfRangeException(nameof(result));
        }
    }

    private ReviewResult ReviewLocked(TreeReviewRequest request, ReviewRun run, out DateTimeOffset ended)
    {
        var repository = request.Repository;
        var wholeFolder = (string)null;
        var changeSets = _changeResolver.Resolve(repository, request.Scope);

        foreach(var changeSet in changeSets)
        {
            run.Tree = changeSet.Tree;
            _changeSetReview.Review(repository, changeSet, request.SettingsPath, run);
            wholeFolder = changeSet.WholeFolder;
        }

        ended = _clock.Now;
        var folder = string.CompareOrdinal(wholeFolder, string.Empty) == 0 ? Path.GetFileName(repository.WorkFolder) : wholeFolder;
        var judgment = run.StructureJudgedAt(ended, folder);

        if(judgment != null && _structureJudgments != null)
            _structureJudgments.Save(repository, judgment);

        var reviewed = new ReviewedRepository
        {
            Judgment = judgment,
            Repository = repository,
            OnlyChange = changeSets.Count == 1 ? changeSets[0] : null,
            RemoteAddress = FindRemoteAddress(repository, request.Scope)
        };

        return run.ToResult(ended - request.Started, reviewed);
    }

    // the remote a push goes to, otherwise origin, otherwise the first one: where the reviewed commit is hosted
    private string FindRemoteAddress(RepositoryLocation repository, ReviewScope scope)
    {
        try
        {
            var names = _git.RemoteNames(repository);
            var name = ChooseRemote(names, scope);
            var address = name == null ? null : _git.RemoteUrl(repository, name);

            return RemoteAddress.PublicOf(string.IsNullOrEmpty(address) && scope.Kind == ScopeKind.Push ? scope.RemoteUrl : address);
        }
        catch(Exception)
        {
            // only a line of the report depends on the address: a remote that cannot be read must never change the review
            return string.Empty;
        }
    }

    private static string ChooseRemote(IReadOnlyList<string> names, ReviewScope scope)
    {
        if(scope.Kind == ScopeKind.Push && HasRemote(names, scope.RemoteName))
            return scope.RemoteName;

        if(HasRemote(names, DefaultRemote))
            return DefaultRemote;

        return names.Count > 0 ? names[0] : null;
    }

    private static bool HasRemote(IReadOnlyList<string> names, string name)
    {
        foreach(var candidate in names)
        {
            if(string.CompareOrdinal(candidate, name) == 0)
                return true;
        }

        return false;
    }

    private ReviewResult CreateIncompleteResult(string reason, DateTimeOffset started, DateTimeOffset? ended = null)
    {
        var coverage = new List<Coverage> { new Coverage("review scope", CoverageStatus.Failed, string.IsNullOrWhiteSpace(reason) ? "no reason was given" : reason) };

        return new ReviewResult
        {
            Outcome = ReviewOutcome.Incomplete,
            Findings = new List<Finding>(),
            Coverage = coverage,
            Skipped = new List<string>(),
            Summary = "The review is incomplete.",
            Duration = (ended.HasValue ? ended.Value : _clock.Now) - started
        };
    }
}