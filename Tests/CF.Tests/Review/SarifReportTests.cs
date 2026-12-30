using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Cli.Commands;
using CF.Cli.Console;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Texts;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The SARIF report of "commitfence review ... --format sarif": what a build server reads for each kind of ending, and that
/// nothing of the machine is in it.
/// </summary>
public sealed class SarifReportTests
{
    private static string CorePath { get; } = "src/My Core.cs";
    private static string Allow { get; } = "// commitfence:allow TEAM010: generated code";
    private static readonly string[] _hookSarifArguments = new string[] { "review", "--hook", "pre-push", "origin", "https://example.invalid/origin", "--format", "sarif" };

    /// <summary>
    /// A blocked review emits SARIF driver, rule, location, provenance, and invocation details matching the CLI outcome without machine paths.
    /// </summary>
    [Fact]
    public void ABlockedReviewIsReportedWithItsRuleLocationAndVerdictAndTheConsoleKeepsTheText()
    {
        using(var harness = new ReviewHarness())
        {
            var after = ReviewSources.Class("Core", ReviewSources.SignBad);

            AddChanges(harness, ReviewSources.Settings(ReviewSources.Team010), after);

            var plain = harness.Run("review", "--base", "old", "--head", "new");
            var report = harness.Run("review", "--base", "old", "--head", "new", "--format", "sarif");
            var filed = harness.Run("review", "--base", "old", "--head", "new", "--format", "sarif", "--output", "out/report.sarif");

            Assert.Equal(ExitCode.Blocked, report.ExitCode);
            Assert.Equal(report.ExitCode, plain.ExitCode);
            Assert.Equal(report.ExitCode, filed.ExitCode);
            Assert.Empty(report.Error);
            var written = File.ReadAllText(Path.Combine(harness.RepositoryFolder, "out", "report.sarif"));

            Assert.Equal(report.Output, written);
            Assert.Equal(plain.Output, filed.Output);
            Assert.DoesNotContain("\"$schema\"", filed.Output, StringComparison.Ordinal);

            var log = ReadLog(report.Output);

            Assert.Equal("https://json.schemastore.org/sarif-2.1.0.json", log.Schema);
            Assert.Equal("2.1.0", log.Version);
            var run = Assert.Single(log.Runs);
            var driver = run.Tool.Driver;

            Assert.Equal("CommitFence", driver.Name);
            Assert.Equal(FixedProduct.ProgramVersion, driver.Version);
            var rule = Assert.Single(driver.Rules);

            Assert.Equal("TEAM010", rule.Id);
            Assert.Equal("No braces around a single-line if", rule.ShortDescription.Text);
            Assert.Equal("team", rule.Properties.Source);

            var result = Assert.Single(run.Results);

            Assert.Equal("TEAM010", result.RuleId);
            Assert.Equal("error", result.Level);
            var location = Assert.Single(result.Locations).PhysicalLocation;

            Assert.Equal("src/My%20Core.cs", location.ArtifactLocation.Uri);
            Assert.Equal("%SRCROOT%", location.ArtifactLocation.UriBaseId);
            Assert.NotNull(location.Region);
            Assert.Equal(ReviewSources.LineOf(after, "if(x > 0)"), location.Region.StartLine);
            Assert.DoesNotContain("\"suppressions\"", report.Output, StringComparison.Ordinal);

            var properties = run.Properties;

            Assert.Equal("blocked", properties.Outcome);
            Assert.Equal(1, properties.ExitCode);
            Assert.False(properties.Quick);
            Assert.Contains("\"commitfence/quick\"", report.Output, StringComparison.Ordinal);
            Assert.Equal(FakeGit.IdOf("new"), properties.Commit);
            var provenance = Assert.Single(run.VersionControlProvenance);

            Assert.Equal("https://example.invalid/origin", provenance.RepositoryUri);
            Assert.Equal(FakeGit.IdOf("new"), provenance.RevisionId);
            var hookInput = $"refs/heads/main {FakeGit.IdOf("new")} refs/heads/main {FakeGit.IdOf("old")}\n";
            var pushed = harness.RunWithInput(_hookSarifArguments, hookInput);
            var pushedRun = ReadLog(pushed.Output).Runs[0];

            Assert.Equal(FakeGit.IdOf("new"), pushedRun.VersionControlProvenance[0].RevisionId);
            var invocation = Assert.Single(run.Invocations);

            Assert.True(invocation.ExecutionSuccessful);
            Assert.Equal(1, invocation.ExitCode);
            AssertNoPathOfThisMachine(harness, report.Output);
        }
    }

    /// <summary>
    /// A warned review records unsuppressed warnings without a suppressions key and marks allow-commented findings as accepted suppressions.
    /// </summary>
    [Fact]
    public void AWarnedReviewReportsAWarningAndTheFindingSetAsideAsAnAcceptedSuppression()
    {
        using(var harness = new ReviewHarness())
        {
            var warn = ReviewSources.Team010.Replace("\"block\"", "\"warn\"", StringComparison.Ordinal);
            var after = ReviewSources.Class("Core", "public int Sign(int x)\n{\n    if(x > 0) { return 1; } " + Allow + "\n    if(x < 0) { return 2; }\n\n    return 0;\n}");

            AddChanges(harness, ReviewSources.Settings(warn), after);

            var report = harness.Run("review", "--base", "old", "--head", "new", "--format", "sarif");

            Assert.Equal(ExitCode.Passed, report.ExitCode);
            var run = Assert.Single(ReadLog(report.Output).Runs);
            var results = run.Results;

            Assert.Equal(2, results.Count);
            var warning = SingleResultBySuppression(results, false);

            Assert.Equal("warning", warning.Level);
            Assert.NotNull(warning.Locations[0].PhysicalLocation.Region);
            Assert.Equal(ReviewSources.LineOf(after, "if(x < 0)"), warning.Locations[0].PhysicalLocation.Region.StartLine);
            var setAside = SingleResultBySuppression(results, true);
            var suppression = Assert.Single(setAside.Suppressions);

            // Only the set-aside result carries the key: the warning has no suppressions key at all, not even null.
            Assert.Equal(1, TextPieces.CountOf(report.Output, "\"suppressions\""));
            Assert.Equal("inSource", suppression.Kind);
            Assert.Equal("accepted", suppression.Status);
            Assert.Equal("generated code", suppression.Justification);
            Assert.NotNull(suppression.Location);
            Assert.NotNull(suppression.Location.PhysicalLocation.Region);
            Assert.Equal(ReviewSources.LineOf(after, "commitfence:allow"), suppression.Location.PhysicalLocation.Region.StartLine);
            Assert.Equal("warned", run.Properties.Outcome);
            Assert.True(run.Invocations[0].ExecutionSuccessful);
            AssertNoPathOfThisMachine(harness, report.Output);
        }
    }

    /// <summary>
    /// An incomplete quick review sets <c>executionSuccessful</c> to false and records coverage gaps without leaking local paths.
    /// </summary>
    [Fact]
    public void AnIncompleteQuickReviewSaysSoInItsInvocationAndNamesNoPathOfTheMachine()
    {
        using(var harness = new ReviewHarness())
        {
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), ReviewSources.Settings(ReviewSources.Team010));

            var report = harness.Run("review", "--files", "src/Missing.cs", "--quick", "--format", "sarif");

            Assert.Equal(ExitCode.Incomplete, report.ExitCode);
            var run = Assert.Single(ReadLog(report.Output).Runs);
            var invocation = Assert.Single(run.Invocations);

            Assert.False(invocation.ExecutionSuccessful);
            Assert.Contains("\"executionSuccessful\"", report.Output, StringComparison.Ordinal);
            Assert.Equal(2, invocation.ExitCode);
            var notification = Assert.Single(invocation.ToolExecutionNotifications);

            Assert.StartsWith("src/Missing.cs:", notification.Message.Text, StringComparison.Ordinal);
            var properties = run.Properties;

            Assert.Equal("incomplete", properties.Outcome);
            Assert.Equal(2, properties.ExitCode);
            Assert.True(properties.Quick);
            Assert.Contains("src/Missing.cs", properties.Coverage.Entries[0].What, StringComparison.Ordinal);
            Assert.Empty(run.Results);
            AssertNoPathOfThisMachine(harness, report.Output);
        }
    }

    /// <summary>
    /// A blocked review with uncovered files keeps the blocked outcome while reporting a failed invocation and error notification.
    /// </summary>
    [Fact]
    public void ABlockedReviewThatCouldNotCoverEverythingStillSaysItIsIncomplete()
    {
        using(var harness = new ReviewHarness())
        {
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), ReviewSources.Settings(ReviewSources.Team010));
            Directory.CreateDirectory(Path.Combine(harness.RepositoryFolder, "src"));
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, CorePath), ReviewSources.Class("Core", ReviewSources.SignBad));

            var report = harness.Run("review", "--files", CorePath, "src/Missing.cs", "--format", "sarif");

            Assert.Equal(ExitCode.Blocked, report.ExitCode);
            var run = Assert.Single(ReadLog(report.Output).Runs);

            Assert.Equal("blocked", run.Properties.Outcome);
            var invocation = Assert.Single(run.Invocations);

            Assert.False(invocation.ExecutionSuccessful);
            Assert.Contains("\"executionSuccessful\"", report.Output, StringComparison.Ordinal);
            Assert.Equal(1, invocation.ExitCode);
            var notification = Assert.Single(invocation.ToolExecutionNotifications);

            Assert.StartsWith("src/Missing.cs:", notification.Message.Text, StringComparison.Ordinal);
            Assert.Equal("error", notification.Level);
            AssertNoPathOfThisMachine(harness, report.Output);
        }
    }

    /// <summary>
    /// Path sanitization strips external absolute or UNC paths while rewriting repository paths to relative paths and leaving URLs intact.
    /// </summary>
    /// <param name="text">The diagnostic text to sanitize.</param>
    /// <param name="expected">The expected sanitized diagnostic text.</param>
    [Theory]
    [InlineData("failed in /workspaces/runner/private/Build.cs(12,5): boom", "failed in <path>(12,5): boom")]
    [InlineData("failed in \"C:\\Build Cache\\private\\Build.cs\": boom", "failed in <path>: boom")]
    [InlineData("failed in C:\\Build Cache\\private\\Build.cs(12,5): boom", "failed in <path>(12,5): boom")]
    [InlineData("failed in \\\\build-server\\share\\private\\Build.cs(3): boom", "failed in <path>(3): boom")]
    [InlineData("failed in '\\\\build-server\\my share\\private\\Build.cs': boom", "failed in <path>: boom")]
    [InlineData("failed in \"/Users/me/My Project/private/Build.cs\": boom", "failed in <path>: boom")]
    [InlineData("failed in /work/repo/src/A.cs(3,1): boom", "failed in src/A.cs(3,1): boom")]
    [InlineData("failed in \"/work/repo/src/My Core.cs\": boom", "failed in \"src/My Core.cs\": boom")]
    [InlineData("see https://example.invalid/a/b and and/or the next one", "see https://example.invalid/a/b and and/or the next one")]
    [InlineData("see file:///C:/Users/me/x.cs and https://example.invalid/a/b", "see <path> and https://example.invalid/a/b")]
    [InlineData("copy \\\\build-server\\my share\\private\\Build.cs(3) to C:\\Build Cache\\x.cs(12,5): boom", "copy <path>(3) to <path>(12,5): boom")]
    [InlineData("copy C:\\Build Cache\\x.cs(12,5) to \\\\build-server\\my share\\private\\Build.cs(3): boom", "copy <path>(12,5) to <path>(3): boom")]
    [InlineData("copy \\\\build-server\\my share\\private\\Build.cs to /var/drop/Build.cs", "copy <path> to <path>")]
    [InlineData("C:\\a\\x.dll;\\\\srv\\share\\y.dll", "<path>;<path>")]
    [InlineData("file://privsrv/privshare/privB.cs;D:\\priv A\\priv B\\privC.dll: boom", "<path>;<path>: boom")]
    [InlineData("it's file:///privhome/privme/privB.cs;\\\\privsrv\\priv share\\privB.cs(3): boom", "it's <path>;<path>(3): boom")]
    [InlineData("see file:///privhome/privB.cs;/privhome/privrunner/C:\\priv Users\\privB.cs(12,5): boom", "see <path>;<path><path>(12,5): boom")]
    [InlineData("C:\\privA\\privB.cs;/privhome/privrunner/C:\\privUsers\\privB.cs: boom", "<path>;<path><path>: boom")]
    [InlineData("C:\\privA\\privB.cs;/C:/privUsers/privB.cs: boom", "<path>;/<path>: boom")]
    [InlineData("see file:///privhome/privB.cs;'D:\\priv A\\privC.dll': boom", "see <path>;<path>: boom")]
    [InlineData("see file:///work/private;a.cs and the next one", "see <path> and the next one")]
    [InlineData("see file:///work/private;/a.cs and the next one", "see <path> and the next one")]
    [InlineData("C:\\privA\\privB.cs;/privhome/priv me/privB.cs: boom", "<path>: boom")]
    [InlineData("C:\\privA\\priv B.dll;/privhome/privme/privB.cs: boom", "<path>;<path>: boom")]
    [InlineData("C:\\privA\\privB.cs;/privhome/priv me/privB.cs;/privhome/privrunner/C:\\priv Users\\privB.cs(3): boom", "<path>;<path><path>(3): boom")]
    [InlineData("see file:///privhome/privB(1).cs;/privhome/priv(1)/privB.cs is denied", "see <path> is denied")]
    [InlineData("see file:///privhome/privB.cs,/privhome/Report(old).cs is denied", "see <path> is denied")]
    [InlineData("see file:///privhome/privB.cs,/privhome/privme/privB.cs(12,5): boom", "see <path>,<path>(12,5): boom")]
    [InlineData("see file:///privhome/privB.cs;", "see <path>")]
    [InlineData("Rejected file:///build/refs.rsp;/mnt/build/CustomerExport;471308", "Rejected <path>")]
    [InlineData("could not copy C:\\priv\\x.dll to '\\\\privsrv\\priv share\\y.dll': denied", "could not copy <path> to <path>: denied")]
    [InlineData("could not find /privhome/runner/C:\\privUsers\\priv me\\x.cs", "could not find <path><path>")]
    [InlineData("could not open \\\\.\\C:\\privUsers\\privme\\x.cs", "could not open <path><path>")]
    [InlineData("source=/privhome/a/file:///privUsers/me/x.cs", "source=<path><path>")]
    public void TextFromTheBuildOrGitLosesEveryAbsolutePathWhateverItsForm(string text, string expected)
    {
        var paths = PathsOfRepository();

        Assert.Equal(expected, paths.Clean(text));
        Assert.Equal("Use /api/users here", paths.CleanAuthored("Use /api/users here"));
        Assert.Equal("src/A.cs", paths.CleanAuthored("/work/repo/src/A.cs"));
    }

    /// <summary>
    /// The folders of the machine leave the team's own words for every message alike: the repository first, then the longest
    /// other folder, with either separator, inside a longer path or alone.
    /// </summary>
    /// <param name="text">The text the team wrote.</param>
    /// <param name="expected">The text the report shows.</param>
    [Theory]
    [InlineData("see /work/repo/src/A.cs and /work/repo", "see src/A.cs and %SRCROOT%")]
    [InlineData("see \\work\\repo\\src\\A.cs and \\work\\repo", "see src\\A.cs and %SRCROOT%")]
    [InlineData("see /work/repo\\src/A.cs and \\work\\repo/src\\A.cs", "see src/A.cs and src\\A.cs")]
    [InlineData("see /work/repo/tools/x.dll and \\work\\repo\\tools", "see tools/x.dll and tools")]
    [InlineData("see /opt/fence/bin/x.dll and /opt/fence/bin", "see <path>/x.dll and <path>")]
    [InlineData("see \\opt\\fence\\bin\\x.dll and \\opt\\fence\\bin/x.dll", "see <path>/x.dll and <path>/x.dll")]
    [InlineData("see /opt/fence/lib/x.dll and \\opt\\fence", "see <path>/lib/x.dll and <path>")]
    [InlineData("write braces, see docs/style.md", "write braces, see docs/style.md")]
    public void EveryMessageLosesTheFoldersOfTheMachineTheRepositoryFirstAndThenTheLongest(string text, string expected)
    {
        var paths = PathsOf("/work/repo/tools", "/opt/fence/bin", "/opt/fence/commitfence");

        Assert.Equal(expected, paths.CleanAuthored(text));
        Assert.Equal(expected, paths.CleanAuthored(text));
    }

    /// <summary>
    /// SARIF artifact URIs normalize relative paths and reject rooted, UNC, or parent-escaping paths.
    /// </summary>
    /// <param name="file">The input file path.</param>
    /// <param name="expected">The expected relative SARIF URI, or null when rejected.</param>
    [Theory]
    [InlineData("src/My Core.cs", "src/My%20Core.cs")]
    [InlineData("src/a\\b.cs", "src/a%5Cb.cs")]
    [InlineData("./src//Core.cs", "src/Core.cs")]
    [InlineData("/work/Repo/src/A.cs", null)]
    [InlineData("/work/repo/src/A.cs", null)]
    [InlineData("C:/work/repo/src/A.cs", null)]
    [InlineData("\\\\server\\share\\A.cs", null)]
    [InlineData("src/../../A.cs", null)]
    public void ALocationIsTheRepositoryRelativePathAsGitGivesItAndNeverAnotherFile(string file, string expected)
    {
        Assert.Equal(expected, SarifPaths.RelativeUri(file));
    }

    /// <summary>
    /// When an exempted finding's path is outside the repository, its suppression omits location details without failing or leaking the path.
    /// </summary>
    [Fact]
    public void AnAcceptedSuppressionStaysOnItsResultWhenThePlaceOfTheCommentCannotBeGiven()
    {
        var finding = new Finding
        {
            RuleId = "CS0168",
            Source = FindingSource.Compiler,
            Severity = Severity.Warn,
            Language = "csharp",
            File = "/elsewhere/obj/Generated.cs",
            Line = 4,
            Column = 1,
            Message = "unused"
        };
        var result = new ReviewResult
        {
            Outcome = ReviewOutcome.Clean,
            Findings = Array.Empty<Finding>(),
            Coverage = Array.Empty<Coverage>(),
            Skipped = Array.Empty<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.Zero,
            ExemptedFindings = new ExemptedFinding[] { new ExemptedFinding(finding, 3, "generated code") }
        };
        var output = new StringWriter();

        new SarifReporter(output, "1.0.0", PathsOfRepository()).Write(result);

        var report = output.ToString();

        var item = Assert.Single(ReadLog(report).Runs[0].Results);

        Assert.DoesNotContain("\"locations\"", report, StringComparison.Ordinal);
        var suppression = Assert.Single(item.Suppressions);

        Assert.Equal("accepted", suppression.Status);
        Assert.Equal("generated code", suppression.Justification);
        Assert.DoesNotContain("\"location\"", report, StringComparison.Ordinal);
        Assert.DoesNotContain("elsewhere", report, StringComparison.Ordinal);
    }

    /// <summary>
    /// Public remote URIs strip embedded credentials and local or file remotes become empty strings.
    /// </summary>
    /// <param name="address">The raw git remote address.</param>
    /// <param name="expected">The expected sanitized public address.</param>
    [Theory]
    [InlineData("https://example.invalid/acme/app.git", "https://example.invalid/acme/app.git")]
    [InlineData("https://user:secret-token@example.invalid/acme/app.git?ref=main#readme", "https://example.invalid/acme/app.git")]
    [InlineData("git@example.invalid:acme/app.git", "ssh://example.invalid/acme/app.git")]
    [InlineData("git@gitlab.com:src/repo.git", "ssh://gitlab.com/src/repo.git")]
    [InlineData(@"git@example.invalid:C:\repos\app.git", "ssh://example.invalid/C%3A%5Crepos%5Capp.git")]
    [InlineData("git@example.invalid:acme/repo#mirror.git", "ssh://example.invalid/acme/repo%23mirror.git")]
    [InlineData("git@ssh.dev.azure.com:v3/org/repo", "ssh://ssh.dev.azure.com/v3/org/repo")]
    [InlineData("git.example.invalid:/srv/git/releases@internal/app.git", "ssh://git.example.invalid/srv/git/releases@internal/app.git")]
    [InlineData("git@example.invalid:acme/my app.git", "")]
    [InlineData("ssh://git@example.invalid:2222/acme/app.git", "ssh://example.invalid:2222/acme/app.git")]
    [InlineData("/srv/git/app.git", "")]
    [InlineData("C:\\repos\\app", "")]
    [InlineData("file:///srv/git/app.git", "")]
    [InlineData("../app", "")]
    [InlineData("", "")]
    public void ARemoteIsNamedByItsAddressWithoutCredentialsAndNeverByALocalPath(string address, string expected)
    {
        Assert.Equal(expected, RemoteAddress.PublicOf(address));
    }

    /// <summary>
    /// An unwritable <c>--output</c> SARIF path fails a passing review with a usage error and preserves a blocked exit code.
    /// </summary>
    [Fact]
    public void AReportThatCannotBeWrittenFailsAReviewThatWouldHavePassedAndSaysWhy()
    {
        using(var harness = new ReviewHarness())
        {
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), ReviewSources.Settings(ReviewSources.Team010));
            Directory.CreateDirectory(Path.Combine(harness.RepositoryFolder, "src"));
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "src/Good.cs"), ReviewSources.Class("Core", ReviewSources.SignOk));
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, CorePath), ReviewSources.Class("Core", ReviewSources.SignBad));
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "blocker"), "a file where a folder is needed");

            var passed = harness.Run("review", "--files", "src/Good.cs", "--format", "sarif", "--output", "blocker/report.sarif");
            var blocked = harness.Run("review", "--files", CorePath, "--format", "sarif", "--output", "blocker/report.sarif");

            Assert.Equal(ExitCode.BadSettingsOrUsage, passed.ExitCode);
            Assert.Contains("blocker/report.sarif", passed.Error, StringComparison.Ordinal);
            Assert.Equal(ExitCode.Blocked, blocked.ExitCode);
            Assert.Contains("blocker/report.sarif", blocked.Error, StringComparison.Ordinal);
        }
    }

    private static SarifResult SingleResultBySuppression(IReadOnlyList<SarifResult> results, bool suppressed)
    {
        var matches = new List<SarifResult>();

        foreach(var item in results)
        {
            if((item.Suppressions != null) == suppressed)
                matches.Add(item);
        }

        return Assert.Single(matches);
    }

    private static SarifLog ReadLog(string report)
    {
        return Assert.IsType<SarifLog>(JsonSerializer.Deserialize(report, SarifJsonContext.Default.SarifLog));
    }

    private static SarifPaths PathsOfRepository()
    {
        return PathsOf("/work/repo", "/program", "/program/commitfence");
    }

    private static SarifPaths PathsOf(string currentFolder, string programFolder, string programPath)
    {
        var environment = new CommandEnvironment
        {
            CurrentFolder = currentFolder,
            ProgramFolder = programFolder,
            ProgramPath = programPath,
            Input = new StringReader(string.Empty),
            Output = new StringWriter(),
            Error = new StringWriter(),
            ShowTrace = false
        };
        var empty = new ReviewResult
        {
            Outcome = ReviewOutcome.Clean,
            Findings = Array.Empty<Finding>(),
            Coverage = Array.Empty<Coverage>(),
            Skipped = Array.Empty<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.Zero
        };

        return SarifPaths.Of(empty, "/work/repo", environment);
    }

    private static void AssertNoPathOfThisMachine(ReviewHarness harness, string report)
    {
        var folders = new string[] { harness.RepositoryFolder, harness.Scratch };

        foreach(var folder in folders)
        {
            // Windows file paths in serialized logs may differ in drive-letter or directory casing.
            Assert.DoesNotContain(folder, report, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(folder.Replace('\\', '/'), report, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(folder.Replace("\\", "\\\\", StringComparison.Ordinal), report, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain("/program", report, StringComparison.Ordinal);
    }

    private static void AddChanges(ReviewHarness harness, string settings, string after)
    {
        harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings });
        harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, [CorePath] = after }, "old");
        harness.WriteCommitToWorkFolder("new");
    }
}