using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using CF.Core.Changes;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>
/// A review that answers from what the test sets and records every scope it was asked to review. A test can hold it at a gate:
/// the review then waits on the thread that runs it until the test lets it go.
/// </summary>
internal sealed class FakeReviewService : IReviewService
{
    private readonly Lock _syncRoot = new Lock();
    private readonly List<ReviewScope> _scopes = new List<ReviewScope>();

    private ReviewedRulesWork _addRules;

    public Func<string, PushScopeAnswer> PushScope { get; set; } = NoPushScope;

    public Func<string, StagedAnswer> StagedNow { get; set; } = OneStagedFile;

    public Func<ReviewScope, ReviewResult> Result { get; set; } = CleanResult;

    public void UseRules(IRuleService rules, string repository)
    {
        _addRules = new ReviewedRulesWork(rules, Path.Combine(repository, "commitfence.json"));
    }

    public Exception Failure { get; set; }

    /// <summary>
    /// When set, a review waits for it before it answers.
    /// </summary>
    public ManualResetEventSlim Gate { get; set; }

    /// <summary>
    /// Set when a review has begun.
    /// </summary>
    public ManualResetEventSlim Entered { get; } = new ManualResetEventSlim();

    public IReadOnlyList<ReviewScope> Scopes
    {
        get
        {
            lock(_syncRoot)
            {
                return _scopes.ToList();
            }
        }
    }

    public int PushScopeAsked { get; private set; }

    public ReviewResult ReviewFiles(string settingsPath, IReadOnlyList<FileToReview> files, bool quick = false, Func<RepositoryLocation> findRepository = null)
    {
        throw new NotSupportedException();
    }

    public ReviewResult ReviewChanges(string folder, ReviewScope scope, string settingsPath)
    {
        lock(_syncRoot)
        {
            _scopes.Add(scope);
        }

        Entered.Set();

        if(Gate != null)
            Gate.Wait();

        if(Failure != null)
            throw Failure;

        var result = Result(scope);

        if(_addRules != null)
            _addRules.AddTo(result);

        return result;
    }

    public StagedAnswer FindStaged(string folder)
    {
        return StagedNow(folder);
    }

    public PushScopeAnswer FindPushScope(string folder, string branch)
    {
        return PushScopeAnswer.None("No push.", branch);
    }

    public PushScopeAnswer FindPushScope(string folder)
    {
        PushScopeAsked++;

        return PushScope(folder);
    }

    private static PushScopeAnswer NoPushScope(string folder)
    {
        return PushScopeAnswer.None("No push.", string.Empty);
    }

    private static StagedAnswer OneStagedFile(string folder)
    {
        return new StagedAnswer
        {
            Staged = new string[] { "a.cs" },
            UnstagedCount = 0,
            StagedFileHasUnstagedChanges = false,
            HeadCommit = "4f2a91c"
        };
    }

    private static ReviewResult CleanResult(ReviewScope scope)
    {
        return Samples.Result(new ResultSample
        {
            Outcome = ReviewOutcome.Clean
        });
    }
}