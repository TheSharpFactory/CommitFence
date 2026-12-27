using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Cli.Commands;
using CF.Cli.Console;
using CF.Composition;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Services;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The reports of "commitfence review --unstaged": the plain text, the prompt and the SARIF log say that the unstaged
/// changes of the working folder were reviewed, give the outcome and exit code of the review, place findings on their
/// repository-relative paths and name no commit, tree or revision. The earlier scopes keep their reports. The test stands
/// in for the review service and runs the normal command line, so each report is written as a user would get it.
/// </summary>
public sealed class UnstagedReportTests : IReviewService, IDisposable
{
    private static string Header { get; } = "CommitFence 1.2.3.0 (/program)\n";
    private static string ScopeLine { get; } = "Reviewing unstaged changes in the working folder.\n";
    private static string CorePath { get; } = "src sub/My Core #1 %b.cs";
    private static string CoreUri { get; } = "src%20sub/My%20Core%20%231%20%25b.cs";
    private static string BrokenPath { get; } = "src sub/Broken.cs";
    private static string Unreadable { get; } = "it could not be read";
    private static string Source { get; } = "line 1\nline 2\nline 3\nline 4\nline 5\n";
    private static string EmptySummary { get; } = "No unstaged change to review.";
    private static string WorkingCopyExcerpt { get; } = "Working-copy excerpt captured during review (the line is marked):\n";

    private readonly TestFolder _folder = new TestFolder();
    private readonly List<ScopeKind> _scopes = new List<ScopeKind>();
    private readonly string _repositoryFolder;
    private readonly string _currentFolder;
    private ReviewResult _next;

    /// <summary>
    /// Makes a repository folder and a folder inside it, both with a space and a URL sign in their names; the command runs in
    /// the inner one.
    /// </summary>
    public UnstagedReportTests()
    {
        _repositoryFolder = Path.Combine(_folder.Path, "my repo #1");
        _currentFolder = Path.Combine(_repositoryFolder, "src sub");
        Directory.CreateDirectory(_currentFolder);
    }

    /// <summary>
    /// With nothing unstaged the review passes, and the text, the prompt and the SARIF log each say that the unstaged changes
    /// were what it looked at; the log is marked unstaged and names no commit, tree or revision.
    /// </summary>
    [Fact]
    public void AnEmptyUnstagedReviewSaysItsScopeInTextPromptAndSarif()
    {
        _next = Unstaged(ReviewOutcome.Clean, new List<Finding>(), new List<Coverage>(), EmptySummary);

        var text = Run("review", "--unstaged");
        var prompt = Run("review", "--unstaged", "--format", "prompt");
        var sarif = Run("review", "--unstaged", "--format", "sarif");

        Assert.Equal(ExitCode.Passed, text.ExitCode);
        Assert.Equal(Header + ScopeLine + EmptySummary + "\n", text.Output);
        Assert.Equal(ExitCode.Passed, prompt.ExitCode);
        Assert.Equal("CommitFence found nothing to fix in the unstaged changes.\n", prompt.Output);
        Assert.Equal(ExitCode.Passed, sarif.ExitCode);
        Assert.Empty(sarif.Error);

        var run = Assert.Single(ReadLog(sarif.Output).Runs);

        Assert.Equal("unstaged", run.Properties.Scope);
        Assert.Equal("clean", run.Properties.Outcome);
        Assert.Equal(0, run.Properties.ExitCode);
        Assert.Equal(EmptySummary, run.Properties.Summary);
        Assert.Equal(0, run.Properties.Coverage.Reviewed);
        Assert.Empty(run.Properties.Coverage.Entries);
        Assert.Empty(run.Results);
        Assert.True(run.Invocations[0].ExecutionSuccessful);
        Assert.Equal(0, run.Invocations[0].ExitCode);
        AssertNamesNoRevision(run, sarif.Output);
        Assert.Equal(new ScopeKind[] { ScopeKind.Unstaged, ScopeKind.Unstaged, ScopeKind.Unstaged }, _scopes);
    }

    /// <summary>
    /// A warning passes the review: the text puts it on its file and line after the scope line, the prompt says it only warns
    /// and quotes the captured working copy, and the log places it on the path relative to the top of the repository, however
    /// deep the folder the command ran in, with every space and URL sign encoded.
    /// </summary>
    [Fact]
    public void AWarnedUnstagedReviewPassesAndPlacesTheWarningOnItsRepositoryRelativeUri()
    {
        var finding = Finding(Severity.Warn);

        _next = Unstaged(ReviewOutcome.Warned, new List<Finding> { finding }, new List<Coverage> { Reviewed(CorePath) }, "1 of 1 files reviewed: 0 blocking, 1 warning.");

        var text = Run("review", "--unstaged");
        var prompt = Run("review", "--unstaged", "--format", "prompt");
        var sarif = Run("review", "--unstaged", "--format", "sarif");

        Assert.Equal(ExitCode.Passed, text.ExitCode);
        Assert.Equal(Header + ScopeLine + CorePath + "(3,5): warning TEAM010: No braces here\n1 of 1 files reviewed: 0 blocking, 1 warning.\n", text.Output);
        Assert.Equal(ExitCode.Passed, prompt.ExitCode);
        Assert.StartsWith("CommitFence, reviewing the unstaged changes in this repository's working folder, found 1 thing in 1 file. Fix it.\n\n1 of 1\nTEAM010\n", prompt.Output, StringComparison.Ordinal);
        Assert.Contains("It only warns: on its own it does not make the review of the unstaged changes fail.\n", prompt.Output, StringComparison.Ordinal);
        Assert.Contains(WorkingCopyExcerpt + "    1 | line 1\n    2 | line 2\n>   3 | line 3\n", prompt.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("push", prompt.Output, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ExitCode.Passed, sarif.ExitCode);

        var run = Assert.Single(ReadLog(sarif.Output).Runs);
        var result = Assert.Single(run.Results);
        var location = Assert.Single(result.Locations).PhysicalLocation;

        Assert.Equal("warning", result.Level);
        Assert.Equal(CoreUri, location.ArtifactLocation.Uri);
        Assert.Equal("%SRCROOT%", location.ArtifactLocation.UriBaseId);
        Assert.Equal(3, location.Region.StartLine);
        Assert.Equal(5, location.Region.StartColumn);
        Assert.Equal("unstaged", run.Properties.Scope);
        Assert.Equal("warned", run.Properties.Outcome);
        Assert.Equal(0, run.Properties.ExitCode);
        Assert.Equal(1, run.Properties.Coverage.Reviewed);
        Assert.True(run.Invocations[0].ExecutionSuccessful);
        AssertNamesNoRevision(run, sarif.Output);
        AssertNoPathOfThisMachine(sarif.Output);
    }

    /// <summary>
    /// A blocking finding fails the review with exit code 1 in every format, and each report says it blocks.
    /// </summary>
    [Fact]
    public void ABlockedUnstagedReviewExitsOneInEveryFormat()
    {
        var finding = Finding(Severity.Block);

        _next = Unstaged(ReviewOutcome.Blocked, new List<Finding> { finding }, new List<Coverage> { Reviewed(CorePath) }, "1 of 1 files reviewed: 1 blocking, 0 warning.");

        var text = Run("review", "--unstaged");
        var prompt = Run("review", "--unstaged", "--format", "prompt");
        var sarif = Run("review", "--unstaged", "--format", "sarif");

        Assert.Equal(ExitCode.Blocked, text.ExitCode);
        Assert.Equal(Header + ScopeLine + CorePath + "(3,5): error TEAM010: No braces here\n1 of 1 files reviewed: 1 blocking, 0 warning.\n", text.Output);
        Assert.Equal(ExitCode.Blocked, prompt.ExitCode);
        Assert.Contains("It blocks: the review of the unstaged changes fails until it is fixed.\n", prompt.Output, StringComparison.Ordinal);
        Assert.Contains(WorkingCopyExcerpt, prompt.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Blocked, sarif.ExitCode);

        var run = Assert.Single(ReadLog(sarif.Output).Runs);

        Assert.Equal("error", Assert.Single(run.Results).Level);
        Assert.Equal("unstaged", run.Properties.Scope);
        Assert.Equal("blocked", run.Properties.Outcome);
        Assert.Equal(1, run.Properties.ExitCode);
        Assert.True(run.Invocations[0].ExecutionSuccessful);
        Assert.Equal(1, run.Invocations[0].ExitCode);
        AssertNamesNoRevision(run, sarif.Output);
    }

    /// <summary>
    /// A changed file that could not be read leaves the review incomplete with exit code 2: the text and the prompt name the
    /// file and why, and the log says the run did not cover everything.
    /// </summary>
    [Fact]
    public void AnIncompleteUnstagedReviewNamesWhatCouldNotBeChecked()
    {
        var summary = "0 of 1 files reviewed: 0 blocking, 0 warning. 1 could not be reviewed, so the review is incomplete.";

        _next = Unstaged(ReviewOutcome.Incomplete, new List<Finding>(), new List<Coverage> { Failed(BrokenPath) }, summary);

        var text = Run("review", "--unstaged");
        var prompt = Run("review", "--unstaged", "--format", "prompt");
        var sarif = Run("review", "--unstaged", "--format", "sarif");

        Assert.Equal(ExitCode.Incomplete, text.ExitCode);
        Assert.Equal(Header + ScopeLine + BrokenPath + ": incomplete: " + Unreadable + "\n" + summary + "\n", text.Output);
        Assert.Equal(ExitCode.Incomplete, prompt.ExitCode);
        Assert.Equal("CommitFence found nothing to fix in the unstaged changes, but it could not check everything.\n\nWhat in the unstaged changes could not be checked:\n- " + BrokenPath + ": " + Unreadable + "\n", prompt.Output);
        Assert.Equal(ExitCode.Incomplete, sarif.ExitCode);

        var run = Assert.Single(ReadLog(sarif.Output).Runs);
        var invocation = run.Invocations[0];
        var notification = Assert.Single(invocation.ToolExecutionNotifications);
        var entry = Assert.Single(run.Properties.Coverage.Entries);

        Assert.Equal("incomplete", run.Properties.Outcome);
        Assert.Equal(2, run.Properties.ExitCode);
        Assert.False(invocation.ExecutionSuccessful);
        Assert.Equal(2, invocation.ExitCode);
        Assert.Equal("error", notification.Level);
        Assert.Equal(BrokenPath + ": " + Unreadable, notification.Message.Text);
        Assert.Equal(0, run.Properties.Coverage.Reviewed);
        Assert.Equal(BrokenPath, entry.What);
        Assert.Equal("file", entry.Kind);
        Assert.Equal("failed", entry.Status);
        AssertNamesNoRevision(run, sarif.Output);
    }

    /// <summary>
    /// A block beside a file that could not be read keeps the blocked exit code, as every review does, and every report still
    /// says what could not be covered.
    /// </summary>
    [Fact]
    public void ABlockedUnstagedReviewThatCouldNotCoverEverythingKeepsTheBlockedExitAndSaysBoth()
    {
        var finding = Finding(Severity.Block);
        var summary = "1 of 2 files reviewed: 1 blocking, 0 warning. 1 could not be reviewed, so the review is incomplete.";

        _next = Unstaged(ReviewOutcome.Blocked, new List<Finding> { finding }, new List<Coverage> { Reviewed(CorePath), Failed(BrokenPath) }, summary);

        var text = Run("review", "--unstaged");
        var prompt = Run("review", "--unstaged", "--format", "prompt");
        var sarif = Run("review", "--unstaged", "--format", "sarif");

        Assert.Equal(ExitCode.Blocked, text.ExitCode);
        Assert.Equal(Header + ScopeLine + CorePath + "(3,5): error TEAM010: No braces here\n" + BrokenPath + ": incomplete: " + Unreadable + "\n" + summary + "\n", text.Output);
        Assert.Equal(ExitCode.Blocked, prompt.ExitCode);
        Assert.Contains("It blocks: the review of the unstaged changes fails until it is fixed.\n", prompt.Output, StringComparison.Ordinal);
        Assert.EndsWith("What in the unstaged changes could not be checked:\n- " + BrokenPath + ": " + Unreadable + "\n", prompt.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Blocked, sarif.ExitCode);

        var run = Assert.Single(ReadLog(sarif.Output).Runs);

        Assert.Equal("blocked", run.Properties.Outcome);
        Assert.Equal(1, run.Properties.ExitCode);
        Assert.False(run.Invocations[0].ExecutionSuccessful);
        Assert.Equal(1, run.Invocations[0].ExitCode);
        Assert.Equal("error", Assert.Single(run.Invocations[0].ToolExecutionNotifications).Level);
        Assert.Equal(1, run.Properties.Coverage.Reviewed);
        Assert.Equal("failed", Assert.Single(run.Properties.Coverage.Entries).Status);
        Assert.Equal(CoreUri, run.Results[0].Locations[0].PhysicalLocation.ArtifactLocation.Uri);
        AssertNamesNoRevision(run, sarif.Output);
    }

    /// <summary>
    /// With --output the console keeps the plain text with its scope line, and the file, under a folder and a name with
    /// spaces and a URL sign, holds the same SARIF log or prompt the console would have shown, with the same exit code.
    /// </summary>
    [Fact]
    public void AnUnstagedReportWrittenToAFileKeepsThePlainTextOnTheConsole()
    {
        var finding = Finding(Severity.Block);

        _next = Unstaged(ReviewOutcome.Blocked, new List<Finding> { finding }, new List<Coverage> { Reviewed(CorePath) }, "1 of 1 files reviewed: 1 blocking, 0 warning.");

        var text = Run("review", "--unstaged");
        var sarif = Run("review", "--unstaged", "--format", "sarif");
        var prompt = Run("review", "--unstaged", "--format", "prompt");
        var sarifFiled = Run("review", "--unstaged", "--format", "sarif", "--output", "out dir/report #1.sarif");
        var promptFiled = Run("review", "--unstaged", "--format", "prompt", "--output", "out dir/prompt %20.txt");

        Assert.Equal(ExitCode.Blocked, sarifFiled.ExitCode);
        Assert.Equal(ExitCode.Blocked, promptFiled.ExitCode);
        Assert.Empty(sarifFiled.Error);
        Assert.Equal(text.Output, sarifFiled.Output);
        Assert.Equal(text.Output, promptFiled.Output);
        Assert.Contains(ScopeLine, sarifFiled.Output, StringComparison.Ordinal);

        var writtenLog = ReadWritten("report #1.sarif");
        var writtenPrompt = ReadWritten("prompt %20.txt");

        Assert.Equal(sarif.Output, writtenLog);
        Assert.Equal(prompt.Output, writtenPrompt);
        Assert.Equal("unstaged", ReadLog(writtenLog).Runs[0].Properties.Scope);
        AssertNoPathOfThisMachine(writtenLog);
    }

    /// <summary>
    /// A report that cannot be written turns a passing unstaged review into a usage failure and keeps a blocked one blocked,
    /// saying why on the error stream, as for every other review.
    /// </summary>
    [Fact]
    public void AnUnstagedReportThatCannotBeWrittenFailsAPassingReviewAndKeepsABlockedOne()
    {
        File.WriteAllText(Path.Combine(_currentFolder, "blocker"), "a file where a folder is needed");

        _next = Unstaged(ReviewOutcome.Clean, new List<Finding>(), new List<Coverage>(), EmptySummary);

        var passed = Run("review", "--unstaged", "--format", "sarif", "--output", "blocker/report.sarif");

        _next = Unstaged(ReviewOutcome.Blocked, new List<Finding> { Finding(Severity.Block) }, new List<Coverage> { Reviewed(CorePath) }, "1 of 1 files reviewed: 1 blocking, 0 warning.");

        var blocked = Run("review", "--unstaged", "--format", "sarif", "--output", "blocker/report.sarif");

        Assert.Equal(ExitCode.BadSettingsOrUsage, passed.ExitCode);
        Assert.StartsWith("The report could not be written to blocker/report.sarif: ", passed.Error, StringComparison.Ordinal);
        Assert.Contains(ScopeLine, passed.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Blocked, blocked.ExitCode);
        Assert.StartsWith("The report could not be written to blocker/report.sarif: ", blocked.Error, StringComparison.Ordinal);
    }

    /// <summary>
    /// Even a result that carries a commit, trees and a remote is written for the working folder alone when it reviewed the
    /// unstaged changes: the log names no commit, no tree and no revision for a code host to place it on.
    /// </summary>
    [Fact]
    public void AnUnstagedLogNamesNoCommitTreeOrRevisionEvenWhenTheResultCarriesThem()
    {
        var result = new ReviewResult
        {
            Outcome = ReviewOutcome.Clean,
            Scope = ScopeKind.Unstaged,
            Findings = new List<Finding>(),
            Coverage = new List<Coverage>(),
            Skipped = new List<string>(),
            Summary = EmptySummary,
            CommitReviewed = FakeGit.IdOf("new"),
            TreeReviewed = FakeGit.IdOf("tree"),
            BaseTreeReviewed = FakeGit.IdOf("base"),
            RemoteAddress = "https://example.invalid/origin"
        };
        var output = new StringWriter();

        new SarifReporter(output, "1.0.0", SarifPaths.Of(result, _repositoryFolder, EnvironmentOf(new StringWriter(), new StringWriter())), true).Write(result);

        var report = output.ToString();

        var run = Assert.Single(ReadLog(report).Runs);

        Assert.Equal("unstaged", run.Properties.Scope);
        AssertNamesNoRevision(run, report);
    }

    /// <summary>
    /// The staged and range reviews keep their reports: no scope line, no scope property, the commit, trees and revision of a
    /// range, and the prompt wording of a review before a push.
    /// </summary>
    [Fact]
    public void EarlierScopesKeepTheirReports()
    {
        _next = Earlier(ScopeKind.Staged);

        var staged = Run("review", "--staged");
        var stagedPrompt = Run("review", "--staged", "--format", "prompt");

        _next = Earlier(ScopeKind.Range);

        var range = Run("review", "--base", "old", "--head", "new", "--format", "sarif");

        var run = Assert.Single(ReadLog(range.Output).Runs);

        Assert.Equal(Header + "1 of 1 files reviewed: 0 blocking, 0 warning.\n", staged.Output);
        Assert.Equal("CommitFence found nothing to fix.\n", stagedPrompt.Output);
        Assert.DoesNotContain("commitfence/scope", range.Output, StringComparison.Ordinal);
        Assert.Null(run.Properties.Scope);
        Assert.Equal(FakeGit.IdOf("new"), run.Properties.Commit);
        Assert.Equal(FakeGit.IdOf("tree"), run.Properties.TreeReviewed);
        Assert.Equal(FakeGit.IdOf("base"), run.Properties.BaseTreeReviewed);
        Assert.Equal(FakeGit.IdOf("new"), Assert.Single(run.VersionControlProvenance).RevisionId);
        Assert.Equal(new ScopeKind[] { ScopeKind.Staged, ScopeKind.Staged, ScopeKind.Range }, _scopes);
    }

    /// <summary>
    /// Deletes the folders of the test.
    /// </summary>
    public void Dispose()
    {
        _folder.Dispose();
    }

    ReviewResult IReviewService.ReviewFiles(string settingsPath, IReadOnlyList<FileToReview> files, bool quick, Func<RepositoryLocation> findRepository)
    {
        throw new NotSupportedException();
    }

    ReviewResult IReviewService.ReviewChanges(string folder, ReviewScope scope, string settingsPath)
    {
        _scopes.Add(scope.Kind);

        return _next;
    }

    PushScopeAnswer IReviewService.FindPushScope(string folder)
    {
        throw new NotSupportedException();
    }

    StagedAnswer IReviewService.FindStaged(string folder)
    {
        throw new NotSupportedException();
    }

    PushScopeAnswer IReviewService.FindPushScope(string folder, string branch)
    {
        throw new NotSupportedException();
    }

    private static Finding Finding(Severity severity)
    {
        return new Finding
        {
            RuleId = "TEAM010",
            Source = FindingSource.CodeRule,
            Severity = severity,
            Language = "csharp",
            File = CorePath,
            Line = 3,
            Column = 5,
            Message = "No braces here"
        };
    }

    private static Coverage Reviewed(string path)
    {
        return new Coverage(path, CoverageStatus.Reviewed, string.Empty, CoverageKind.File);
    }

    private static Coverage Failed(string path)
    {
        return new Coverage(path, CoverageStatus.Failed, Unreadable, CoverageKind.File);
    }

    private ReviewResult Unstaged(ReviewOutcome outcome, List<Finding> findings, List<Coverage> coverage, string summary)
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach(var finding in findings)
        {
            sources[finding.File] = Source;
        }

        return new ReviewResult
        {
            Outcome = outcome,
            Scope = ScopeKind.Unstaged,
            Findings = findings,
            Coverage = coverage,
            Skipped = new List<string>(),
            Summary = summary,
            Sources = sources,
            Repository = new RepositoryLocation(_repositoryFolder, Path.Combine(_repositoryFolder, ".git"))
        };
    }

    private ReviewResult Earlier(ScopeKind scope)
    {
        return new ReviewResult
        {
            Outcome = ReviewOutcome.Clean,
            Scope = scope,
            Findings = new List<Finding>(),
            Coverage = new List<Coverage> { Reviewed(CorePath) },
            Skipped = new List<string>(),
            Summary = "1 of 1 files reviewed: 0 blocking, 0 warning.",
            CommitReviewed = FakeGit.IdOf("new"),
            TreeReviewed = FakeGit.IdOf("tree"),
            BaseTreeReviewed = FakeGit.IdOf("base"),
            RemoteAddress = "https://example.invalid/origin",
            Repository = new RepositoryLocation(_repositoryFolder, Path.Combine(_repositoryFolder, ".git"))
        };
    }

    private string ReadWritten(string name)
    {
        return File.ReadAllText(Path.Combine(_currentFolder, "out dir", name)).ReplaceLineEndings("\n");
    }

    private static SarifLog ReadLog(string report)
    {
        return Assert.IsType<SarifLog>(JsonSerializer.Deserialize(report, SarifJsonContext.Default.SarifLog));
    }

    private static void AssertNamesNoRevision(SarifRun run, string report)
    {
        Assert.Null(run.Properties.Commit);
        Assert.Null(run.Properties.TreeReviewed);
        Assert.Null(run.Properties.BaseTreeReviewed);
        Assert.Null(run.VersionControlProvenance);
        Assert.Contains("\"commitfence/scope\": \"unstaged\"", report, StringComparison.Ordinal);
        Assert.DoesNotContain("commitfence/commit", report, StringComparison.Ordinal);
        Assert.DoesNotContain("treeReviewed", report, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("revisionId", report, StringComparison.Ordinal);
        Assert.DoesNotContain("push", report, StringComparison.OrdinalIgnoreCase);
    }

    private void AssertNoPathOfThisMachine(string report)
    {
        foreach(var folder in new string[] { _repositoryFolder, _folder.Path })
        {
            // Windows file paths in serialized logs may differ in drive-letter or directory casing.
            Assert.DoesNotContain(folder, report, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(folder.Replace('\\', '/'), report, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(folder.Replace("\\", "\\\\", StringComparison.Ordinal), report, StringComparison.OrdinalIgnoreCase);
        }
    }

    private CommandEnvironment EnvironmentOf(StringWriter output, StringWriter error)
    {
        return new CommandEnvironment
        {
            CurrentFolder = _currentFolder,
            ProgramFolder = "/program",
            ProgramPath = "/program/commitfence",
            Input = new StringReader(string.Empty),
            Output = output,
            Error = error,
            ShowTrace = false
        };
    }

    private CommandOutcome Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var runner = new CommandRunner(new CommitFenceServices { ProductInfo = new FixedProduct(), Review = this }, EnvironmentOf(output, error));
        var exitCode = runner.Run(args);

        return new CommandOutcome(exitCode, output.ToString().ReplaceLineEndings("\n"), error.ToString().ReplaceLineEndings("\n"));
    }
}