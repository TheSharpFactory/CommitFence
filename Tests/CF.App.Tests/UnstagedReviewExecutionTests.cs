using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// A run of the unstaged review from the desktop: one call to the shared review with the unstaged scope, nothing looked up before
/// it, and the verdict each outcome of that review gets. The review answers from a test service.
/// </summary>
public sealed class UnstagedReviewExecutionTests
{
    private static string WorkFolder { get; } = @"C:\work\invoicing";

    private readonly FakeReviewService _service = new FakeReviewService();
    private readonly FixedClock _clock = new FixedClock(Samples.Now);

    private int _stagedAsked;
    private ReviewResult _answer;

    /// <summary>
    /// Every test answers the index lookup with one staged file and counts it, and answers a review with the result it sets.
    /// </summary>
    public UnstagedReviewExecutionTests()
    {
        _service.StagedNow = CountStagedLookup;
        _service.Result = Answer;
    }

    /// <summary>
    /// A run of the unstaged changes is one call to the shared review, with the unstaged scope from the app, which records no
    /// history. The index and the push are not looked up, and the outcome belongs to the unstaged review.
    /// </summary>
    [Fact]
    public async Task ARunCallsTheSharedReviewOnceWithTheUnstagedScopeAndLooksUpNothing()
    {
        _answer = UnstagedResult(ReviewOutcome.Clean, new List<Finding>(), Covered("src/Invoice.cs"));
        var execution = new ReviewExecution(_service, Samples.Folder(WorkFolder));

        var ran = await execution.ExecuteAsync(ReviewKind.Unstaged, string.Empty);

        var scope = Assert.Single(_service.Scopes);
        Assert.Equal(ScopeKind.Unstaged, scope.Kind);
        Assert.Equal(ReviewSource.App, scope.Source);
        Assert.False(scope.RecordsHistory);
        Assert.False(scope.Quick);
        Assert.Equal(0, _service.PushScopeAsked);
        Assert.Equal(0, _stagedAsked);
        Assert.Equal(ReviewKind.Unstaged, ran.Kind);
        Assert.Same(_answer, ran.Result);
        Assert.Null(ran.Problem);
        Assert.Null(ran.Scope);
        Assert.Null(ran.Staged);
    }

    /// <summary>
    /// Each Run is its own call: a second run after an empty result asks the review again, and still looks up nothing first.
    /// </summary>
    [Fact]
    public void EachRunIsOneCallAndAnEmptyResultCanRunAgain()
    {
        _answer = UnstagedResult(ReviewOutcome.Clean, new List<Finding>(), new List<Coverage>());
        var execution = new ReviewExecution(_service, Samples.Folder(WorkFolder));
        var verdicts = new ReviewVerdicts(_clock);

        var first = execution.Execute(ReviewKind.Unstaged, string.Empty);
        var verdict = ReviewVerdicts.DescribeUnstaged(first.Result, verdicts.ReviewedNow());
        var second = execution.Execute(ReviewKind.Unstaged, string.Empty);

        Assert.Equal(VerdictKind.NothingUnstaged, verdict.Kind);
        Assert.NotEqual(VerdictKind.NothingStaged, verdict.Kind);
        Assert.Equal(2, _service.Scopes.Count);
        Assert.Equal(ScopeKind.Unstaged, _service.Scopes[1].Kind);
        Assert.Same(_answer, second.Result);
        Assert.Equal(0, _service.PushScopeAsked);
        Assert.Equal(0, _stagedAsked);
    }

    /// <summary>
    /// A settings file that cannot be used comes back as the problem the banner shows, named as the staged and folder reviews name
    /// it, with no result, so the page keeps what it showed before the run.
    /// </summary>
    [Fact]
    public void BadSettingsComeBackAsTheBannerProblemWithNoResult()
    {
        _service.Failure = new SettingsException("The value of severity must be block or warn.", 4, 17);
        var execution = new ReviewExecution(_service, Samples.Folder(WorkFolder));

        var ran = execution.Execute(ReviewKind.Unstaged, string.Empty);

        Assert.Null(ran.Result);
        Assert.Equal("commitfence.json (in the working folder)(4,17): The value of severity must be block or warn.", ran.Problem);
        Assert.Empty(ran.Rules);
        Assert.Equal(ReviewKind.Unstaged, ran.Kind);
        Assert.Single(_service.Scopes);
        Assert.Equal(0, _service.PushScopeAsked);
        Assert.Equal(0, _stagedAsked);
    }

    /// <summary>
    /// A failure the review did not expect is not turned into a result: it reaches the page, which shows its banner.
    /// </summary>
    [Fact]
    public void AnUnexpectedFailureReachesTheCaller()
    {
        _service.Failure = new InvalidOperationException("The disk went away.");
        var execution = new ReviewExecution(_service, Samples.Folder(WorkFolder));

        var failure = Assert.Throws<InvalidOperationException>(RunUnstaged(execution));

        Assert.Equal("The disk went away.", failure.Message);
        Assert.Equal(0, _service.PushScopeAsked);
        Assert.Equal(0, _stagedAsked);
    }

    /// <summary>
    /// The push, the staged changes and a folder run as they did: the push is looked up first, the index is read first, and a
    /// folder looks up neither.
    /// </summary>
    [Fact]
    public void TheOtherKindsRunAsTheyDid()
    {
        _answer = UnstagedResult(ReviewOutcome.Clean, new List<Finding>(), Covered("a.cs"));
        _service.PushScope = PushFound;
        var execution = new ReviewExecution(_service, Samples.Folder(WorkFolder));

        var push = execution.Execute(ReviewKind.Push, string.Empty);
        var staged = execution.Execute(ReviewKind.Staged, string.Empty);
        var folder = execution.Execute(ReviewKind.Folder, WorkFolder);

        Assert.Equal(1, _service.PushScopeAsked);
        Assert.Equal(1, _stagedAsked);
        Assert.Equal(3, _service.Scopes.Count);
        Assert.Equal(ScopeKind.Push, _service.Scopes[0].Kind);
        Assert.Equal(ScopeKind.Staged, _service.Scopes[1].Kind);
        Assert.Equal(ScopeKind.WholeFolder, _service.Scopes[2].Kind);
        Assert.Equal(WorkFolder, _service.Scopes[2].TargetPath);
        Assert.NotNull(push.Scope);
        Assert.NotNull(staged.Staged);
        Assert.Null(folder.Scope);
        Assert.Equal(ReviewKind.Push, push.Kind);
        Assert.Equal(ReviewKind.Staged, staged.Kind);
        Assert.Equal(ReviewKind.Folder, folder.Kind);
    }

    /// <summary>
    /// Before the first run the head names its scope and says it was not reviewed yet, has the glyph of the unstaged changes and the
    /// fact of what a run reads, holds no button (Review now is the bar's), and names no file and no count, since nothing was read
    /// from git.
    /// </summary>
    [Fact]
    public void BeforeTheFirstRunTheHeadNamesItsScopeAndNoFile()
    {
        var verdict = ReviewVerdicts.UnstagedBefore();

        Assert.Equal(VerdictKind.UnstagedReady, verdict.Kind);
        Assert.Equal(ReviewStates.Blank(ReviewKind.Unstaged).Verdict.Heading, verdict.Heading);
        Assert.Equal("Unstaged changes", verdict.Heading);
        Assert.Equal("Not reviewed yet. CommitFence checks unstaged edits and reviews new files in full before you git add.", verdict.Lead);
        Assert.Equal("git add", verdict.LeadCode);
        Assert.True(verdict.ShowsResultHead);
        Assert.False(verdict.HasButton);
        Assert.True(verdict.ShowsIdleUnstagedGlyph);
        Assert.False(verdict.ShowsIdleStagedGlyph);
        Assert.False(verdict.ShowsStagedInstead);
        Assert.False(verdict.HasBadge);
        Assert.Empty(verdict.Counts);
        Assert.Equal("On disk, against the staged copy", Assert.Single(verdict.Facts).Text);
        Assert.True(verdict.Facts[0].IsUnstaged);
        Assert.Empty(verdict.FileRows);
    }

    /// <summary>
    /// A run that found no change with code to check says so, names the time only, offers the staged review instead and leaves the
    /// run to the bar's Review again.
    /// </summary>
    [Fact]
    public void AnEmptyResultSaysNothingIsUnstagedAndOffersTheStagedReviewInstead()
    {
        var result = UnstagedResult(ReviewOutcome.Clean, new List<Finding>(), new List<Coverage>());

        var verdict = ReviewVerdicts.DescribeUnstaged(result, Samples.Now);

        Assert.Equal(VerdictKind.NothingUnstaged, verdict.Kind);
        Assert.Equal("No unstaged changes to review", verdict.Heading);
        Assert.StartsWith("Git found no unstaged source changes eligible for review. Deleted files and mode-only changes have no code to check;", verdict.Lead);
        Assert.Empty(verdict.Counts);
        var time = Assert.Single(verdict.Facts);
        Assert.True(time.IsTime);
        Assert.Equal("0.8 s, " + LocalMinute(Samples.Now), time.Text);
        Assert.True(verdict.ShowsStagedInstead);
        Assert.Equal("Review staged changes instead", VerdictViewModel.StagedInsteadText);
        Assert.True(verdict.ShowsResultHead);
        Assert.True(verdict.ShowsIdleUnstagedGlyph);
        Assert.False(verdict.HasButton);
        Assert.False(verdict.HasBadge);
        Assert.Equal(ExitCode.Passed, result.ExitCode);
    }

    /// <summary>
    /// Files reviewed with no finding: nothing blocks, the allow tile with the glyph of the unstaged changes, and the facts say what
    /// was read, how many files and when, at the moment the result was shown and not a later one.
    /// </summary>
    [Fact]
    public void ACleanResultSaysNothingBlocksWithTheWorkingCopyFacts()
    {
        var result = UnstagedResult(ReviewOutcome.Clean, new List<Finding>(), Covered("src/Invoice.cs", "src/Payment.cs", "src/Ledger.cs"));
        var reviewedAt = Samples.Now.AddMinutes(-7);

        var verdict = ReviewVerdicts.DescribeUnstaged(result, reviewedAt);

        Assert.Equal(VerdictKind.UnstagedClean, verdict.Kind);
        Assert.Equal("No blocking findings in unstaged changes", verdict.Heading);
        var count = Assert.Single(verdict.Counts);
        Assert.Equal("No findings", count.Text);
        Assert.Equal(CountPieceKind.Allow, count.Kind);
        Assert.Equal(new string[] { "On disk, against the staged copy", "3 files", "0.8 s, " + LocalMinute(reviewedAt) }, TextsOf(verdict.Facts));
        Assert.Equal("unstaged", verdict.Facts[0].IconKey);
        Assert.True(verdict.IsAllowedTile);
        Assert.True(verdict.IsUnstagedClean);
        Assert.False(verdict.ShowsCheckTile);
        Assert.True(verdict.HasBadge);
        Assert.False(verdict.ShowsResultHead);
    }

    /// <summary>
    /// Warnings only: nothing blocks, the warn tile carries the glyph of the unstaged changes and not the staged one.
    /// </summary>
    [Fact]
    public void AWarningResultSaysNothingBlocksAndCountsTheWarnings()
    {
        var findings = new List<Finding> { Warning("src/Invoice.cs", 12), Warning("src/Invoice.cs", 40) };
        var result = UnstagedResult(ReviewOutcome.Warned, findings, Covered("src/Invoice.cs", "src/Payment.cs"));

        var verdict = ReviewVerdicts.DescribeUnstaged(result, Samples.Now);

        Assert.Equal(VerdictKind.UnstagedFindings, verdict.Kind);
        Assert.Equal("No blocking findings in unstaged changes", verdict.Heading);
        var count = Assert.Single(verdict.Counts);
        Assert.Equal("2 findings would only warn", count.Text);
        Assert.Equal(CountPieceKind.Warn, count.Kind);
        Assert.False(verdict.HasBlocking);
        Assert.True(verdict.ShowsWarnTile);
        Assert.True(verdict.ShowsWarnUnstagedGlyph);
        Assert.False(verdict.ShowsWarnStagedGlyph);
        Assert.False(verdict.ShowsBlockTile);
        Assert.Equal(ExitCode.Passed, result.ExitCode);
    }

    /// <summary>
    /// A blocking finding decides the verdict even when a file could not be checked, as the shared review decides it: the blocking
    /// heading stays, and a piece beside the other counts, with the off glyph, says how many files the reasons list names.
    /// </summary>
    [Fact]
    public void ABlockingFindingKeepsTheBlockingHeadingEvenWithAFileNotChecked()
    {
        var findings = new List<Finding> { Blocking("src/Invoice.cs", 88), Warning("src/Invoice.cs", 12), Warning("src/Payment.cs", 3) };
        var coverage = Covered("src/Invoice.cs", "src/Payment.cs");

        coverage.Add(Samples.NotReviewed("src/Ledger.cs", "The file changed while it was read."));
        var result = UnstagedResult(ReviewOutcome.Blocked, findings, coverage);

        var verdict = ReviewVerdicts.DescribeUnstaged(result, Samples.Now);

        Assert.Equal(VerdictKind.UnstagedFindings, verdict.Kind);
        Assert.Equal("1 blocking finding in unstaged changes", verdict.Heading);
        Assert.Equal(new string[] { "1 blocking finding", "2 would only warn", "1 file could not be checked" }, CountTexts(verdict.Counts));
        Assert.Equal(CountPieceKind.Block, verdict.Counts[0].Kind);
        Assert.Equal(CountPieceKind.Warn, verdict.Counts[1].Kind);
        Assert.Equal(CountPieceKind.NotChecked, verdict.Counts[2].Kind);
        Assert.Equal("3 files", verdict.Facts[1].Text);
        Assert.True(verdict.HasBlocking);
        Assert.True(verdict.ShowsBlockTile);
        Assert.True(verdict.ShowsBlockUnstagedGlyph);
        Assert.False(verdict.ShowsBlockStagedGlyph);
        Assert.False(verdict.ShowsWarnTile);
        Assert.False(verdict.IsIncomplete);
        Assert.Equal(ExitCode.Blocked, result.ExitCode);
    }

    /// <summary>
    /// Two blocking findings are counted in the heading and the count.
    /// </summary>
    [Fact]
    public void BlockingFindingsAreCountedInTheHeading()
    {
        var findings = new List<Finding> { Blocking("src/Invoice.cs", 88), Blocking("src/Invoice.cs", 90) };
        var result = UnstagedResult(ReviewOutcome.Blocked, findings, Covered("src/Invoice.cs"));

        var verdict = ReviewVerdicts.DescribeUnstaged(result, Samples.Now);

        Assert.Equal("2 blocking findings in unstaged changes", verdict.Heading);
        Assert.Equal(new string[] { "2 blocking findings" }, CountTexts(verdict.Counts));
        Assert.Equal("1 file", verdict.Facts[1].Text);
    }

    /// <summary>
    /// With failed coverage and no blocking finding the review is incomplete: it says it could not finish, keeps the facts it knows,
    /// and keeps its warnings as findings with their marks.
    /// </summary>
    [Fact]
    public void FailedCoverageWithoutABlockIsIncomplete()
    {
        var coverage = Covered("src/Invoice.cs");

        coverage.Add(Samples.NotReviewed("src/Payment.cs", "src/Payment.cs has an unresolved merge. Resolve it, then review again."));
        var result = UnstagedResult(ReviewOutcome.Incomplete, new List<Finding> { Warning("src/Invoice.cs", 12) }, coverage);

        var verdict = ReviewVerdicts.DescribeUnstaged(result, Samples.Now);

        Assert.Equal(VerdictKind.Incomplete, verdict.Kind);
        Assert.Equal("Review incomplete", verdict.Heading);
        var count = Assert.Single(verdict.Counts);
        Assert.Equal("The review could not finish. Fix what is listed below, then review again.", count.Text);
        Assert.Equal(CountPieceKind.Plain, count.Kind);
        Assert.Equal("On disk, against the staged copy", verdict.Facts[0].Text);
        Assert.Equal("2 files", verdict.Facts[1].Text);
        Assert.True(verdict.IsIncomplete);
        Assert.False(verdict.HasBlocking);
        Assert.False(verdict.IsUnstaged);
        Assert.Equal(ExitCode.Incomplete, result.ExitCode);
    }

    /// <summary>
    /// An unmerged index ends the review before any file is analyzed: no file is covered, nothing is found, and the verdict is
    /// incomplete, never the empty state.
    /// </summary>
    [Fact]
    public void AFailedDiscoveryIsIncompleteAndNotEmpty()
    {
        var coverage = new List<Coverage> { new Coverage("unstaged changes", CoverageStatus.Failed, "src/Invoice.cs has an unresolved merge.", CoverageKind.Rule) };
        var result = UnstagedResult(ReviewOutcome.Incomplete, new List<Finding>(), coverage);

        var verdict = ReviewVerdicts.DescribeUnstaged(result, Samples.Now);

        Assert.Equal(VerdictKind.Incomplete, verdict.Kind);
        Assert.Equal(new string[] { "On disk, against the staged copy", "0.8 s, " + LocalMinute(Samples.Now) }, TextsOf(verdict.Facts));
    }

    /// <summary>
    /// The screen's clock gives the moment a result is shown, which the rows and the verdict share.
    /// </summary>
    [Fact]
    public void TheMomentOfAReviewIsTheScreensClock()
    {
        var verdicts = new ReviewVerdicts(_clock);

        Assert.Equal(Samples.Now, verdicts.ReviewedNow());
    }

    /// <summary>
    /// The verdicts the staged review shows keep their glyphs: the warn tile of a staged review holds the staged glyph.
    /// </summary>
    [Fact]
    public void TheStagedWarnTileKeepsItsGlyph()
    {
        var verdicts = new ReviewVerdicts(_clock);
        var result = UnstagedResult(ReviewOutcome.Warned, new List<Finding> { Warning("a.cs", 1) }, Covered("a.cs"));

        var verdict = verdicts.DescribeStaged(result, 1, null, "4f2a91c");

        Assert.True(verdict.ShowsWarnTile);
        Assert.True(verdict.ShowsWarnStagedGlyph);
        Assert.False(verdict.ShowsWarnUnstagedGlyph);
        Assert.False(verdict.IsUnstaged);
    }

    private StagedAnswer CountStagedLookup(string folder)
    {
        _stagedAsked++;

        return new StagedAnswer
        {
            Staged = new string[] { "a.cs" },
            UnstagedCount = 0,
            StagedFileHasUnstagedChanges = false,
            HeadCommit = "4f2a91c"
        };
    }

    private ReviewResult Answer(ReviewScope scope)
    {
        return _answer;
    }

    private static Action RunUnstaged(ReviewExecution execution)
    {
        return new UnstagedRun(execution).Run;
    }

    private static PushScopeAnswer PushFound(string folder)
    {
        return Samples.PushToOrigin();
    }

    private static ReviewResult UnstagedResult(ReviewOutcome outcome, List<Finding> findings, List<Coverage> coverage)
    {
        return new ReviewResult
        {
            Outcome = outcome,
            Findings = findings,
            Coverage = coverage,
            Skipped = new List<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.FromSeconds(0.8),
            Scope = ScopeKind.Unstaged
        };
    }

    private static List<Coverage> Covered(params string[] files)
    {
        var coverage = new List<Coverage>();

        foreach(var file in files)
        {
            coverage.Add(Samples.Reviewed(file));
        }

        return coverage;
    }

    private static Finding Blocking(string file, int line)
    {
        return Samples.Finding(new FindingSample { File = file, Line = line, RuleId = "TEAM010", Severity = Severity.Block });
    }

    private static Finding Warning(string file, int line)
    {
        return Samples.Finding(new FindingSample { File = file, Line = line, RuleId = "TEAM020", Severity = Severity.Warn });
    }

    private static string LocalMinute(DateTimeOffset moment)
    {
        return moment.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    private static string[] TextsOf(IReadOnlyList<FactViewModel> facts)
    {
        var texts = new string[facts.Count];

        for(var i = 0; i < facts.Count; i++)
        {
            texts[i] = facts[i].Text;
        }

        return texts;
    }

    private static string[] CountTexts(IReadOnlyList<CountPieceViewModel> counts)
    {
        var texts = new string[counts.Count];

        for(var i = 0; i < counts.Count; i++)
        {
            texts[i] = counts[i].Text;
        }

        return texts;
    }

    /// <summary>
    /// One run of the unstaged review, as an action a test can hand to Assert.Throws.
    /// </summary>
    private sealed class UnstagedRun
    {
        private readonly ReviewExecution _execution;

        public UnstagedRun(ReviewExecution execution)
        {
            _execution = execution;
        }

        public void Run()
        {
            _execution.Execute(ReviewKind.Unstaged, string.Empty);
        }
    }
}