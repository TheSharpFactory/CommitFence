using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// Reviews what a push, the staged content, a range or the unstaged changes change in a repository: finds the repository,
/// takes the program's lock, and either resolves the scope into change sets and reviews each, or hands the unstaged changes
/// to their own review, which reads the working folder and no tree.
/// </summary>
/// <remarks>
/// When the scope cannot be established the result is incomplete, never a pass. A result of a review of unstaged changes
/// says its scope and, once the repository is found, the repository, also when it is incomplete; it names no tree and no
/// commit, and it is never kept in the history of reviews.
/// </remarks>
public sealed class TreeReview
{
    private static string DefaultRemote { get; } = "origin";

    private static string NoUnstagedReview { get; } = "unstaged changes cannot be reviewed here: this review was built without the review of unstaged changes";

    private readonly IClock _clock;
    private readonly IGit _git;
    private readonly IProgramLock _programLock;
    private readonly ChangeResolver _changeResolver;
    private readonly ChangeSetReview _changeSetReview;
    private readonly IReviewHistory _history;
    private readonly UnstagedFileReview _unstagedReview;

    /// <summary>
    /// Creates the review.
    /// </summary>
    /// <param name="parts">The repository, settings, history and change set review the review works with.</param>
    public TreeReview(TreeReviewParts parts)
    {
        _clock = parts.Clock;
        _git = parts.Git;
        _programLock = parts.ProgramLock;
        _changeResolver = parts.ChangeResolver;
        _changeSetReview = parts.ChangeSetReview;
        _history = parts.History;
        _unstagedReview = parts.UnstagedReview;
    }

    /// <summary>
    /// Reviews the change in the repository the folder belongs to. The settings file is read from the working folder
    /// unless a path is given.
    /// </summary>
    /// <param name="folder">The folder used to locate the repository.</param>
    /// <param name="scope">The push, staged content, range or unstaged changes to review.</param>
    /// <param name="settingsPath">The settings path to use, or null to read it from the working folder.</param>
    /// <returns>The findings, coverage and outcome of the review.</returns>
    /// <exception cref="Rules.Settings.SettingsException">The settings file is missing or wrong.</exception>
    public ReviewResult Review(string folder, ReviewScope scope, string settingsPath)
    {
        var started = _clock.Now;
        var repository = (RepositoryLocation)null;

        try
        {
            repository = _git.FindRepository(folder);

            if(repository == null)
                return CreateIncompleteResult(new TreeReviewRequest(null, scope, settingsPath, started), "the current folder is not inside a git repository");

            var request = new TreeReviewRequest(repository, scope, settingsPath, started);

            // an update of the program waits for this review: the lock is held for as long as the review runs
            using(_programLock.HoldForReview())
            {
                // the unstaged changes are in no tree: they never reach the resolver of change sets
                if(scope.Kind == ScopeKind.Unstaged)
                    return ReviewUnstagedLocked(request);

                return FinishLocked(request);
            }
        }
        catch(Exception exception) when(exception is ScopeException || exception is GitException || exception is TimeoutException)
        {
            return CreateIncompleteResult(new TreeReviewRequest(repository, scope, settingsPath, started), FailureText.Describe(exception));
        }
    }

    /// <summary>
    /// Reviews the unstaged changes into a run of their own, neither quick nor of a whole folder. The result names the
    /// repository found, whose work folder is git's root also when the review was started below it, and no tree, no commit
    /// and no remote; nothing is kept in the history of reviews.
    /// </summary>
    private ReviewResult ReviewUnstagedLocked(TreeReviewRequest request)
    {
        if(_unstagedReview == null)
            return CreateIncompleteResult(request, NoUnstagedReview);

        var run = new ReviewRun(false, false) { Scope = ScopeKind.Unstaged };

        try
        {
            _unstagedReview.Review(new UnstagedReviewRequest(request.Repository, request.SettingsPath), run);
        }
        catch(Exception exception) when(exception is ScopeException || exception is GitException || exception is TimeoutException)
        {
            return CreateIncompleteResult(request, FailureText.Describe(exception), _clock.Now);
        }

        var ended = _clock.Now;
        var reviewed = new ReviewedRepository
        {
            Repository = request.Repository
        };

        return run.ToResult(ended - request.Started, reviewed);
    }

    private ReviewResult FinishLocked(TreeReviewRequest request)
    {
        var scope = request.Scope;
        var run = new ReviewRun(scope.Quick, ReviewsWholeFolder(scope));
        var result = (ReviewResult)null;
        var ended = default(DateTimeOffset);

        try
        {
            result = ReviewLocked(request, run, out ended);
        }
        catch(Exception exception) when(exception is ScopeException || exception is GitException || exception is TimeoutException)
        {
            ended = _clock.Now;
            result = CreateIncompleteResult(request, FailureText.Describe(exception), ended);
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
        var changeSets = _changeResolver.Resolve(repository, request.Scope);

        foreach(var changeSet in changeSets)
        {
            run.Tree = changeSet.Tree;
            _changeSetReview.Review(repository, changeSet, request.SettingsPath, run);
        }

        ended = _clock.Now;
        var reviewed = new ReviewedRepository
        {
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

    /// <summary>
    /// The result of a review that could not be done. A review of unstaged changes keeps its scope and the repository, when
    /// it was found; the results of the other scopes name neither, as they always did.
    /// </summary>
    private ReviewResult CreateIncompleteResult(TreeReviewRequest request, string reason, DateTimeOffset? ended = null)
    {
        var coverage = new List<Coverage> { new Coverage("review scope", CoverageStatus.Failed, string.IsNullOrWhiteSpace(reason) ? "no reason was given" : reason) };
        var workingCopy = request.Scope != null && request.Scope.Kind == ScopeKind.Unstaged;

        return new ReviewResult
        {
            Outcome = ReviewOutcome.Incomplete,
            Findings = new List<Finding>(),
            Scope = workingCopy ? ScopeKind.Unstaged : null,
            Repository = workingCopy ? request.Repository : null,
            Coverage = coverage,
            Skipped = new List<string>(),
            Summary = "The review is incomplete.",
            Duration = (ended.HasValue ? ended.Value : _clock.Now) - request.Started
        };
    }
}