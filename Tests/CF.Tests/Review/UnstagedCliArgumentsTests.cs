using System;
using System.Collections.Generic;
using System.IO;
using CF.Cli.Commands;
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
/// commitfence review --unstaged on the command line: it is read as one scope of its own, it takes the usual --settings,
/// --format and --output, it is refused with the usage beside anything else, and it reaches the review service as the
/// unstaged scope. The test stands in for the review service, so the command line is checked apart from the review.
/// </summary>
public sealed class UnstagedCliArgumentsTests : IReviewService, IDisposable
{
    private readonly TestFolder _folder = new TestFolder();
    private readonly List<ReviewScope> _scopes = new List<ReviewScope>();
    private readonly List<string> _settingsPaths = new List<string>();
    private readonly List<string> _folders = new List<string>();

    /// <summary>
    /// The forms of --unstaged that are valid, each with the scope only.
    /// </summary>
    public static TheoryData<string[]> ValidForms { get; } = new TheoryData<string[]>
    {
        new string[] { "review", "--unstaged" },
        new string[] { "review", "--unstaged", "--format", "text" },
        new string[] { "review", "--unstaged", "--format", "prompt" },
        new string[] { "review", "--format", "sarif", "--unstaged" }
    };

    /// <summary>
    /// What --unstaged is refused beside, and the words the refusal says.
    /// </summary>
    public static TheoryData<string[], string> RefusedForms { get; } = new TheoryData<string[], string>
    {
        { new string[] { "review", "--unstaged", "--staged" }, "--unstaged stands alone: it cannot be combined with --staged." },
        { new string[] { "review", "--staged", "--unstaged" }, "--unstaged stands alone: it cannot be combined with --staged." },
        { new string[] { "review", "--unstaged", "--files", "a.cs" }, "--unstaged stands alone: it cannot be combined with --files." },
        { new string[] { "review", "--unstaged", "--all" }, "--unstaged stands alone: it cannot be combined with --all." },
        { new string[] { "review", "--all", "--unstaged" }, "--unstaged stands alone: it cannot be combined with --all." },
        { new string[] { "review", "--unstaged", "--push" }, "--unstaged stands alone: it cannot be combined with --push." },
        { new string[] { "review", "--unstaged", "--base", "HEAD~1" }, "--unstaged stands alone: it cannot be combined with --base." },
        { new string[] { "review", "--unstaged", "--head", "HEAD" }, "--unstaged stands alone: it cannot be combined with --head." },
        { new string[] { "review", "--unstaged", "--quick" }, "--unstaged stands alone: it cannot be combined with --quick." },
        { new string[] { "review", "--unstaged", "--hook", "pre-commit" }, "--unstaged stands alone: it cannot be combined with --hook." },
        { new string[] { "review", "--unstaged", "--hook", "pre-push", "origin", "https://example.com/r.git" }, "--unstaged stands alone: it cannot be combined with --hook." },
        { new string[] { "review", "--unstaged", "a.cs" }, "--unstaged takes no file or folder: it reviews every change git add has not staged, and 'a.cs' is not understood here." },
        { new string[] { "review", "--unstaged", "pre-push", "origin", "https://example.com/r.git" }, "--unstaged takes no file or folder: it reviews every change git add has not staged, and 'pre-push' is not understood here." },
        { new string[] { "review", "--unstaged", "--unstaged" }, "--unstaged was given twice." },
        { new string[] { "review", "--unstaged", "--format", "html" }, "--format knows three words: text, the default, prompt and sarif; 'html' is not one of them." }
    };

    /// <summary>
    /// The forms that were there before --unstaged, each with the scope it still reaches the service as.
    /// </summary>
    public static TheoryData<string[], ScopeKind> EarlierForms { get; } = new TheoryData<string[], ScopeKind>
    {
        { new string[] { "review", "--staged" }, ScopeKind.Staged },
        { new string[] { "review", "--hook", "pre-commit" }, ScopeKind.Staged },
        { new string[] { "review", "--hook", "pre-push", "origin", "https://example.com/r.git" }, ScopeKind.Push },
        { new string[] { "review", "--base", "HEAD~1" }, ScopeKind.Range },
        { new string[] { "review", "--base", "HEAD~1", "--head", "HEAD" }, ScopeKind.Range },
        { new string[] { "review", "--all" }, ScopeKind.WholeFolder }
    };

    /// <summary>
    /// Each valid form reaches the service once, from the folder the command ran in, as the unstaged scope that records no
    /// history and is never quick, with the settings read from the working folder.
    /// </summary>
    /// <param name="args">The command line.</param>
    [Theory]
    [MemberData(nameof(ValidForms))]
    public void UnstagedReachesTheServiceAsTheUnstagedScope(string[] args)
    {
        var outcome = Run(args);

        Assert.Equal(ExitCode.Passed, outcome.ExitCode);
        Assert.Single(_scopes);
        Assert.Equal(ScopeKind.Unstaged, _scopes[0].Kind);
        Assert.False(_scopes[0].RecordsHistory);
        Assert.False(_scopes[0].Quick);
        Assert.Equal(_folder.Path, _folders[0]);
        Assert.Null(_settingsPaths[0]);
    }

    /// <summary>
    /// An explicit --settings reaches the service as the full path of the file, read from the folder the command ran in.
    /// </summary>
    [Fact]
    public void UnstagedTakesTheGivenSettingsFile()
    {
        var outcome = Run("review", "--unstaged", "--settings", "team.json");

        Assert.Equal(ExitCode.Passed, outcome.ExitCode);
        Assert.Equal(ScopeKind.Unstaged, _scopes[0].Kind);
        Assert.Equal(Path.Combine(_folder.Path, "team.json"), _settingsPaths[0]);
    }

    /// <summary>
    /// The arguments keep the report's format and file: SARIF written to the file named by --output, the plain text kept on the
    /// console.
    /// </summary>
    [Fact]
    public void UnstagedReadsTheFormatAndTheOutputFile()
    {
        var parsed = ReviewArguments.Parse(new string[] { "review", "--unstaged", "--format", "sarif", "--output", "report.sarif" });

        Assert.Equal(string.Empty, parsed.Error);
        Assert.Equal(ReviewMode.Unstaged, parsed.Arguments.Mode);
        Assert.True(parsed.Arguments.AsSarif);
        Assert.False(parsed.Arguments.AsPrompt);
        Assert.False(parsed.Arguments.Quick);
        Assert.Equal("report.sarif", parsed.Arguments.OutputPath);
        Assert.False(parsed.Arguments.ReplacesConsoleText);
        Assert.Null(parsed.Arguments.SettingsPath);
    }

    /// <summary>
    /// --unstaged beside another scope, a revision, --quick, a hook's arguments or a file is a wrong use of the command line:
    /// exit 3 with the reason and the usage, and the service is never asked.
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <param name="reason">The sentence that says what is wrong.</param>
    [Theory]
    [MemberData(nameof(RefusedForms))]
    public void UnstagedIsRefusedBesideAnythingElse(string[] args, string reason)
    {
        var outcome = Run(args);

        Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
        Assert.Contains(reason, outcome.Error, StringComparison.Ordinal);
        Assert.Contains("commitfence review --unstaged", outcome.Error, StringComparison.Ordinal);
        Assert.Empty(_scopes);
    }

    /// <summary>
    /// The forms that were there before keep the scope they reach the service as.
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <param name="expected">The scope the service is asked for.</param>
    [Theory]
    [MemberData(nameof(EarlierForms))]
    public void EarlierFormsKeepTheirScope(string[] args, ScopeKind expected)
    {
        var outcome = Run(args);

        Assert.Equal(ExitCode.Passed, outcome.ExitCode);
        Assert.Single(_scopes);
        Assert.Equal(expected, _scopes[0].Kind);
    }

    /// <summary>
    /// With no scope at all, the refusal names --unstaged among the scopes to choose from.
    /// </summary>
    [Fact]
    public void ReviewWithNoScopeNamesUnstaged()
    {
        var outcome = Run("review");

        Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
        Assert.Contains("review needs exactly one of --files, --staged, --unstaged, --hook, --push, --base or --all.", outcome.Error, StringComparison.Ordinal);
        Assert.Empty(_scopes);
    }

    /// <summary>
    /// The help names the command and what it reviews.
    /// </summary>
    [Fact]
    public void HelpNamesUnstaged()
    {
        Assert.Contains("  commitfence review --unstaged    (what the working folder changed and git add has not staged yet, new files included)", UsageText.Text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Deletes the folder the command ran in.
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
        _scopes.Add(scope);
        _settingsPaths.Add(settingsPath);
        _folders.Add(folder);

        return new ReviewResult
        {
            Outcome = ReviewOutcome.Clean,
            Scope = scope.Kind,
            Findings = new List<Finding>(),
            Coverage = new List<Coverage>(),
            Skipped = new List<string>(),
            Summary = "No changes to review."
        };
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

    private CommandOutcome Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var environment = new CommandEnvironment
        {
            CurrentFolder = _folder.Path,
            ProgramFolder = "/program",
            ProgramPath = "/program/commitfence",
            Input = new StringReader(string.Empty),
            Output = output,
            Error = error,
            ShowTrace = false
        };
        var runner = new CommandRunner(new CommitFenceServices { ProductInfo = new FixedProduct(), Review = this }, environment);
        var exitCode = runner.Run(args);

        return new CommandOutcome(exitCode, output.ToString(), error.ToString());
    }
}