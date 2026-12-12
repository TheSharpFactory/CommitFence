using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The contract the review of unstaged changes is built on: its scope, the list a discovery returns, and the scope a result
/// carries. The existing scopes and results keep what they had.
/// </summary>
public sealed class UnstagedContractTests
{
    private static string IndexIdentity { get; } = "index-1";

    private static ChangedFile Modified(string path, params LineRange[] lines)
    {
        return new ChangedFile { Path = path, Language = "csharp", Status = ChangeStatus.Modified, ChangedLines = lines };
    }

    private static ChangedFile Added(string path)
    {
        return new ChangedFile { Path = path, Language = "csharp", Status = ChangeStatus.Added, ChangedLines = new LineRange[] { LineRange.ForWholeFile() } };
    }

    private static ChangedFile Deleted(string path)
    {
        return new ChangedFile { Path = path, Status = ChangeStatus.Deleted, ChangedLines = Array.Empty<LineRange>() };
    }

    private static Dictionary<string, string> Fingerprints(params string[] pathsAndFingerprints)
    {
        var fingerprints = new Dictionary<string, string>(StringComparer.Ordinal);

        for(var i = 0; i < pathsAndFingerprints.Length; i += 2)
        {
            fingerprints.Add(pathsAndFingerprints[i], pathsAndFingerprints[i + 1]);
        }

        return fingerprints;
    }

    private static UnstagedChangeList Discovery(string indexIdentity, string fingerprintOfB)
    {
        var files = new ChangedFile[] { Modified("src/B.cs", LineRange.ForLines(6, 6), LineRange.ForRemovalAfter(9)), Added("src/New.cs") };

        return UnstagedChangeList.Found(indexIdentity, files, Fingerprints("src/B.cs", fingerprintOfB, "src/New.cs", "new"), Array.Empty<string>());
    }

    private static ArgumentException Refusal(ChangedFile file)
    {
        try
        {
            UnstagedChangeList.Found(IndexIdentity, new ChangedFile[] { file }, Fingerprints(), Array.Empty<string>());
        }
        catch(ArgumentException refused)
        {
            return refused;
        }

        return null;
    }

    private static InvalidOperationException RecordingRefusal(ReviewRun run)
    {
        try
        {
            run.RecordAddedFiles(Discovery(IndexIdentity, "patch-b"));
        }
        catch(InvalidOperationException refused)
        {
            return refused;
        }

        return null;
    }

    private static ChangeSet StagedChange()
    {
        var request = new ChangeSetRequest
        {
            Label = "staged",
            BeforeTree = "before-tree",
            Tree = "staged-tree",
            Files = new List<ChangedFile>(),
            Note = "staged."
        };

        return ChangeSet.ForChanges(request, new List<string>()).WithCommit("head-commit");
    }

    /// <summary>The scopes that were there keep their values and defaults; the new one comes after them.</summary>
    [Fact]
    public void ExistingScopesKeepTheirValuesAndDefaults()
    {
        var staged = ReviewScope.ForStaged();
        var folder = ReviewScope.ForWholeFolder(string.Empty);

        Assert.Equal(0, (int)ScopeKind.Push);
        Assert.Equal(1, (int)ScopeKind.Staged);
        Assert.Equal(2, (int)ScopeKind.Range);
        Assert.Equal(3, (int)ScopeKind.WholeFolder);
        Assert.Equal(4, (int)ScopeKind.Unstaged);
        Assert.Equal(ScopeKind.Staged, staged.Kind);
        Assert.False(staged.Quick);
        Assert.True(staged.RecordsHistory);
        Assert.Equal(ScopeKind.WholeFolder, folder.Kind);
        Assert.True(folder.RecordsHistory);
    }

    /// <summary>The unstaged scope names no revision or folder, is never quick and never contributes to the history.</summary>
    [Fact]
    public void UnstagedScopeIsPlainAndRecordsNoHistory()
    {
        var scope = ReviewScope.ForUnstaged();

        var withSource = scope.WithSource(ReviewSource.CommandLine);

        Assert.Equal(ScopeKind.Unstaged, scope.Kind);
        Assert.False(scope.Quick);
        Assert.False(scope.RecordsHistory);
        Assert.Equal(string.Empty, scope.BaseRevision);
        Assert.Equal(string.Empty, scope.HeadRevision);
        Assert.Equal(string.Empty, scope.TargetPath);
        Assert.Equal(ScopeKind.Unstaged, withSource.Kind);
        Assert.False(withSource.RecordsHistory);
    }

    /// <summary>A result made without a scope, and a review run that was given none, carry no scope and keep their summary.</summary>
    [Fact]
    public void ResultsWithoutScopeKeepTheirDefaults()
    {
        var made = new ReviewResult { Outcome = ReviewOutcome.Clean, Findings = new List<Finding>(), Coverage = new List<Coverage>(), Skipped = new List<string>() };

        var fromRun = new ReviewRun().ToResult(TimeSpan.Zero);

        Assert.Null(made.Scope);
        Assert.False(made.ReviewedWorkingCopy);
        Assert.Null(fromRun.Scope);
        Assert.False(fromRun.ReviewedWorkingCopy);
        Assert.Equal("0 of 0 files reviewed: 0 blocking, 0 warning.", fromRun.Summary);
    }

    /// <summary>A staged run keeps the tree and commit of its change and says its scope.</summary>
    [Fact]
    public void StagedRunKeepsItsTreeAndSaysItsScope()
    {
        var run = new ReviewRun { Scope = ScopeKind.Staged };

        var result = run.ToResult(TimeSpan.Zero, new ReviewedRepository { OnlyChange = StagedChange() });

        Assert.Equal(ScopeKind.Staged, result.Scope);
        Assert.False(result.ReviewedWorkingCopy);
        Assert.Equal("staged-tree", result.TreeReviewed);
        Assert.Equal("before-tree", result.BaseTreeReviewed);
        Assert.Equal("head-commit", result.CommitReviewed);
    }

    /// <summary>
    /// An unstaged review with nothing to review passes, says so in plain words, keeps the repository and names no tree or
    /// commit even when it was given a change.
    /// </summary>
    [Fact]
    public void EmptyUnstagedResultPassesAndNamesNoGitState()
    {
        var repository = new RepositoryLocation("C:/work", "C:/work/.git");
        var run = new ReviewRun { Scope = ScopeKind.Unstaged };

        var result = run.ToResult(TimeSpan.Zero, new ReviewedRepository { Repository = repository, OnlyChange = StagedChange() });

        Assert.Equal(ReviewOutcome.Clean, result.Outcome);
        Assert.Equal(ExitCode.Passed, result.ExitCode);
        Assert.Equal(ScopeKind.Unstaged, result.Scope);
        Assert.True(result.ReviewedWorkingCopy);
        Assert.Same(repository, result.Repository);
        Assert.Empty(result.Findings);
        Assert.Empty(result.Coverage);
        Assert.Equal(string.Empty, result.TreeReviewed);
        Assert.Equal(string.Empty, result.BaseTreeReviewed);
        Assert.Equal(string.Empty, result.CommitReviewed);
        Assert.Equal("No unstaged change to review.", result.Summary);
    }

    /// <summary>An unstaged review that judged a file keeps the ordinary summary.</summary>
    [Fact]
    public void UnstagedResultWithAFileKeepsTheOrdinarySummary()
    {
        var run = new ReviewRun { Scope = ScopeKind.Unstaged };

        run.AddCoverage(new Coverage("src/B.cs", CoverageStatus.Reviewed, null, CoverageKind.File));

        var result = run.ToResult(TimeSpan.Zero);

        Assert.Equal(ReviewOutcome.Clean, result.Outcome);
        Assert.Equal("1 of 1 files reviewed: 0 blocking, 0 warning.", result.Summary);
    }

    /// <summary>The files of a discovery come in ordinal order of the path, each once, with their fingerprints and notes.</summary>
    [Fact]
    public void FoundListIsOrderedAndHoldsEachPathOnce()
    {
        var files = new ChangedFile[] { Modified("src/b.cs", LineRange.ForLines(3, 4)), Added("src/A.cs"), Deleted("old/Gone.cs"), Added("src/b.cs") };

        var list = UnstagedChangeList.Found(IndexIdentity, files, Fingerprints("src/b.cs", "patch-b"), new string[] { "nested/ was left out: it is another repository." });

        Assert.True(list.Succeeded);
        Assert.False(list.IsEmpty);
        Assert.Equal(string.Empty, list.Failure);
        Assert.Empty(list.UnmergedPaths);
        Assert.Equal(IndexIdentity, list.IndexIdentity);
        Assert.Equal(3, list.Files.Count);
        Assert.Equal("old/Gone.cs", list.Files[0].Path);
        Assert.Equal("src/A.cs", list.Files[1].Path);
        Assert.Equal("src/b.cs", list.Files[2].Path);
        Assert.Equal(ChangeStatus.Modified, list.Files[2].Status);
        Assert.Equal("patch-b", list.FingerprintOf("src/b.cs"));
        Assert.Equal(string.Empty, list.FingerprintOf("src/A.cs"));
        Assert.Single(list.Notes);
    }

    /// <summary>A discovery that found nothing is an empty success.</summary>
    [Fact]
    public void FoundNothingIsAnEmptySuccess()
    {
        var list = UnstagedChangeList.Found(IndexIdentity, Array.Empty<ChangedFile>(), Fingerprints(), Array.Empty<string>());

        Assert.True(list.Succeeded);
        Assert.True(list.IsEmpty);
    }

    /// <summary>An entry that breaks the promised shape is refused rather than reviewed with lines it does not have.</summary>
    [Fact]
    public void EntriesOutsideTheContractAreRefused()
    {
        var addedWithLines = new ChangedFile { Path = "src/A.cs", Status = ChangeStatus.Added, ChangedLines = new LineRange[] { LineRange.ForLines(1, 3) } };
        var modifiedWithoutLines = Modified("src/B.cs");
        var modifiedAsWholeFile = Modified("src/B.cs", LineRange.ForWholeFile());
        var renamed = new ChangedFile { Path = "src/C.cs", PreviousPath = "src/Old.cs", Status = ChangeStatus.Renamed, ChangedLines = Array.Empty<LineRange>() };
        var folder = Added("nested/");

        Assert.NotNull(Refusal(addedWithLines));
        Assert.NotNull(Refusal(modifiedWithoutLines));
        Assert.NotNull(Refusal(modifiedAsWholeFile));
        Assert.NotNull(Refusal(renamed));
        Assert.NotNull(Refusal(folder));
    }

    /// <summary>An unmerged index fails the whole discovery and names each unresolved path once.</summary>
    [Fact]
    public void UnmergedIndexFailsTheWholeDiscovery()
    {
        var list = UnstagedChangeList.Unmerged(new string[] { "src/Z.cs", "src/A.cs", "src/Z.cs" });

        Assert.False(list.Succeeded);
        Assert.False(list.IsEmpty);
        Assert.Empty(list.Files);
        Assert.Equal(new string[] { "src/A.cs", "src/Z.cs" }, list.UnmergedPaths);
        Assert.Equal("the index has unresolved conflicts in src/A.cs, src/Z.cs; resolve them and review again", list.Failure);
    }

    /// <summary>A listing git could not complete fails the whole discovery with its reason.</summary>
    [Fact]
    public void FailedListingHoldsNoFile()
    {
        var list = UnstagedChangeList.Failed("git could not list the untracked files");

        Assert.False(list.Succeeded);
        Assert.Empty(list.Files);
        Assert.Empty(list.UnmergedPaths);
        Assert.Equal("git could not list the untracked files", list.Failure);
    }

    /// <summary>Two discoveries agree only when the index, every file, its lines and its fingerprint are the same.</summary>
    [Fact]
    public void ConsistencyComparesIndexFilesLinesAndFingerprints()
    {
        var before = Discovery(IndexIdentity, "patch-b");

        var same = Discovery(IndexIdentity, "patch-b");
        var otherIndex = Discovery("index-2", "patch-b");
        var otherPatch = Discovery(IndexIdentity, "patch-b2");
        var fewerFiles = UnstagedChangeList.Found(IndexIdentity, new ChangedFile[] { Added("src/New.cs") }, Fingerprints("src/New.cs", "new"), Array.Empty<string>());

        Assert.True(before.IsConsistentWith(same));
        Assert.False(before.IsConsistentWith(otherIndex));
        Assert.Empty(before.PathsThatDifferFrom(otherIndex));
        Assert.False(before.IsConsistentWith(otherPatch));
        Assert.Equal(new string[] { "src/B.cs" }, before.PathsThatDifferFrom(otherPatch));
        Assert.Equal(new string[] { "src/B.cs" }, before.PathsThatDifferFrom(fewerFiles));
        Assert.False(before.IsConsistentWith(UnstagedChangeList.Failed("git stopped")));
    }

    /// <summary>
    /// Of a discovery with tracked, added and deleted files, the result names only the additions as added, by exact path, and
    /// infers nothing from a file the coverage names.
    /// </summary>
    [Fact]
    public void ResultNamesOnlyTheDiscoveredAdditions()
    {
        var files = new ChangedFile[] { Modified("src/B.cs", LineRange.ForLines(6, 6)), Added("src/New.cs"), Deleted("old/Gone.cs") };
        var discovery = UnstagedChangeList.Found(IndexIdentity, files, Fingerprints("src/B.cs", "patch-b"), Array.Empty<string>());
        var run = new ReviewRun { Scope = ScopeKind.Unstaged };

        run.AddCoverage(new Coverage("src/B.cs", CoverageStatus.Reviewed, null, CoverageKind.File));
        run.AddCoverage(new Coverage("src/Other.cs", CoverageStatus.Reviewed, null, CoverageKind.File));

        run.RecordAddedFiles(discovery);

        var result = run.ToResult(TimeSpan.Zero);

        Assert.True(result.IsAddedFile("src/New.cs"));
        Assert.False(result.IsAddedFile("src/new.cs"));
        Assert.False(result.IsAddedFile("src/B.cs"));
        Assert.False(result.IsAddedFile("old/Gone.cs"));
        Assert.False(result.IsAddedFile("src/Other.cs"));
        Assert.False(result.IsAddedFile(null));
    }

    /// <summary>An unstaged review with nothing discovered, or a failed discovery, names no file as added.</summary>
    [Fact]
    public void EmptyOrFailedDiscoveryNamesNoAddition()
    {
        var empty = new ReviewRun { Scope = ScopeKind.Unstaged };
        var failed = new ReviewRun { Scope = ScopeKind.Unstaged };

        empty.RecordAddedFiles(UnstagedChangeList.Found(IndexIdentity, Array.Empty<ChangedFile>(), Fingerprints(), Array.Empty<string>()));
        failed.RecordAddedFiles(UnstagedChangeList.Failed("git could not list the untracked files"));

        var emptyResult = empty.ToResult(TimeSpan.Zero);
        var failedResult = failed.ToResult(TimeSpan.Zero);

        Assert.False(emptyResult.IsAddedFile("src/New.cs"));
        Assert.Equal("No unstaged change to review.", emptyResult.Summary);
        Assert.False(failedResult.IsAddedFile("src/New.cs"));
    }

    /// <summary>
    /// The earlier scopes, a run given none and a result made without a run name no file as added, and only an unstaged run
    /// may record additions.
    /// </summary>
    [Fact]
    public void EarlierScopesNameNoAddition()
    {
        var made = new ReviewResult { Outcome = ReviewOutcome.Clean, Findings = new List<Finding>(), Coverage = new List<Coverage>(), Skipped = new List<string>() };
        var staged = new ReviewRun { Scope = ScopeKind.Staged };
        var unnamed = new ReviewRun();

        var stagedResult = staged.ToResult(TimeSpan.Zero, new ReviewedRepository { OnlyChange = StagedChange() });
        var unnamedResult = unnamed.ToResult(TimeSpan.Zero);

        Assert.False(made.IsAddedFile("src/New.cs"));
        Assert.False(stagedResult.IsAddedFile("src/New.cs"));
        Assert.False(unnamedResult.IsAddedFile("src/New.cs"));
        Assert.NotNull(RecordingRefusal(staged));
        Assert.NotNull(RecordingRefusal(unnamed));
    }

    /// <summary>A result keeps the additions it was made with, whatever the run records afterwards.</summary>
    [Fact]
    public void ResultKeepsItsAdditionsAfterTheRunRecordsMore()
    {
        var run = new ReviewRun { Scope = ScopeKind.Unstaged };

        run.RecordAddedFiles(Discovery(IndexIdentity, "patch-b"));

        var first = run.ToResult(TimeSpan.Zero);

        run.RecordAddedFiles(UnstagedChangeList.Found(IndexIdentity, new ChangedFile[] { Added("src/Later.cs") }, Fingerprints(), Array.Empty<string>()));

        var second = run.ToResult(TimeSpan.Zero);

        Assert.True(first.IsAddedFile("src/New.cs"));
        Assert.False(first.IsAddedFile("src/Later.cs"));
        Assert.True(second.IsAddedFile("src/New.cs"));
        Assert.True(second.IsAddedFile("src/Later.cs"));
    }
}