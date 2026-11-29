using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// unless a path is given.
    /// </summary>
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
                using(_reviewLock.Acquire(repository))
                {
                    return FinishLocked(repository, scope, settingsPath, started);
                }
            }
        }
        catch(Exception exception) when(exception is ScopeException || exception is GitException || exception is TimeoutException)
        {
            return CreateIncompleteResult(FailureText.Describe(exception), started);
        }
    }

    private ReviewResult FinishLocked(RepositoryLocation repository, ReviewScope scope, string settingsPath, DateTimeOffset started)
    {
        var run = new ReviewRun(scope.Quick);
        ReviewResult result;
        DateTimeOffset ended;

        try
        {
            result = ReviewLocked(repository, scope, settingsPath, started, run, out ended);
        }
        catch(Exception exception) when(exception is ScopeException or GitException or TimeoutException)
        {
            ended = _clock.Now;
            result = CreateIncompleteResult(FailureText.Describe(exception), started, ended);
        }

        if(scope.Kind == ScopeKind.Push && scope.RecordsHistory && _history != null)
            Record(repository, scope.Source, result, ended, run.RanBuild);

        return result;
    }

    private void Record(RepositoryLocation repository, ReviewSource source, ReviewResult result, DateTimeOffset ended, bool full)
    {
        try
        {
            var files = result.Coverage.Where(entry => entry.Kind == CoverageKind.File && entry.Status == CoverageStatus.Reviewed)
                .Select(entry => entry.What).Distinct(StringComparer.Ordinal).Count();
            var counts = result.CountByRule().Select(count => new RecordedRuleCount(count.RuleId, count.Count)).ToList();
            var outcome = result.Outcome switch
            {
                ReviewOutcome.Clean => RecordedReviewOutcome.Clean,
                ReviewOutcome.Warned => RecordedReviewOutcome.Warned,
                ReviewOutcome.Blocked => RecordedReviewOutcome.Blocked,
                ReviewOutcome.Incomplete => RecordedReviewOutcome.Incomplete,
                _ => throw new ArgumentOutOfRangeException(nameof(result))
            };

            var record = new ReviewRecord
            {
                Format = ReviewRecord.CurrentFormat,
                EndedAt = ended.ToUniversalTime(),
                Source = source,
                Outcome = outcome,
                DurationMilliseconds = Math.Max(0, (long)result.Duration.TotalMilliseconds),
                Full = full,
                FilesReviewed = files,
                Findings = counts
            };

            _history.Append(repository, record);
        }
        catch(Exception)
        {
            // Storage failure must never change the finished result of a push review.
        }
    }

    private ReviewResult ReviewLocked(RepositoryLocation repository, ReviewScope scope, string settingsPath, DateTimeOffset started, ReviewRun run, out DateTimeOffset ended)
    {
        string wholeFolder = null;
        var changeSets = _changeResolver.Resolve(repository, scope);

        foreach(var changeSet in changeSets)
        {
            run.Tree = changeSet.Tree;
            _changeSetReview.Review(repository, changeSet, settingsPath, run);
            wholeFolder = changeSet.WholeFolder;
        }

        ended = _clock.Now;
        var folder = wholeFolder == string.Empty ? Path.GetFileName(repository.WorkFolder) : wholeFolder;
        var judgment = run.StructureJudgedAt(ended, folder);

        if(judgment != null)
            _structureJudgments?.Save(repository, judgment);

        var reviewed = new ReviewedRepository
        {
            Judgment = judgment,
            Repository = repository,
            OnlyChange = changeSets.Count == 1 ? changeSets[0] : null,
            RemoteAddress = FindRemoteAddress(repository, scope)
        };

        return run.ToResult(ended - started, reviewed);
    }

    // the remote a push goes to, otherwise origin, otherwise the first one: where the reviewed commit is hosted
    private string FindRemoteAddress(RepositoryLocation repository, ReviewScope scope)
    {
        try
        {
            var names = _git.RemoteNames(repository);
            var name = scope.Kind == ScopeKind.Push && names.Contains(scope.RemoteName) ? scope.RemoteName : names.Contains("origin") ? "origin" : names.Count > 0 ? names[0] : null;
            var address = name == null ? null : _git.RemoteUrl(repository, name);

            return RemoteAddress.PublicOf(string.IsNullOrEmpty(address) && scope.Kind == ScopeKind.Push ? scope.RemoteUrl : address);
        }
        catch(Exception)
        {
            // only a line of the report depends on the address: a remote that cannot be read must never change the review
            return string.Empty;
        }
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
            Duration = (ended ?? _clock.Now) - started
        };
    }
}