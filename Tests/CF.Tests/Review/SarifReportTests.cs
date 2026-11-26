using System.Text.Json;
using CF.Cli.Commands;
using CF.Cli.Console;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The SARIF report of "commitfence review ... --format sarif": what a build server reads for each kind of ending, and that
/// nothing of the machine is in it.
/// </summary>
public sealed class SarifReportTests
{
    private const string _path = "src/My Core.cs";
    private const string _allow = "// commitfence:allow TEAM010: generated code";

    [Fact]
    public void ABlockedReviewIsReportedWithItsRuleLocationAndVerdictAndTheConsoleKeepsTheText()
    {
        using var harness = new ReviewHarness();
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

        var root = JsonElement.Parse(report.Output);
        Assert.Equal("https://json.schemastore.org/sarif-2.1.0.json", root.GetProperty("$schema").GetString());
        Assert.Equal("2.1.0", root.GetProperty("version").GetString());
        var run = Assert.Single(root.GetProperty("runs").EnumerateArray());
        var driver = run.GetProperty("tool").GetProperty("driver");
        Assert.Equal("CommitFence", driver.GetProperty("name").GetString());
        Assert.Equal(FixedProduct.ProgramVersion, driver.GetProperty("version").GetString());
        var rule = Assert.Single(driver.GetProperty("rules").EnumerateArray());
        Assert.Equal("TEAM010", rule.GetProperty("id").GetString());
        Assert.Equal("No braces around a single-line if", rule.GetProperty("shortDescription").GetProperty("text").GetString());
        Assert.Equal("team", rule.GetProperty("properties").GetProperty("commitfence/source").GetString());

        var result = Assert.Single(run.GetProperty("results").EnumerateArray());
        Assert.Equal("TEAM010", result.GetProperty("ruleId").GetString());
        Assert.Equal("error", result.GetProperty("level").GetString());
        var location = Assert.Single(result.GetProperty("locations").EnumerateArray()).GetProperty("physicalLocation");
        Assert.Equal("src/My%20Core.cs", location.GetProperty("artifactLocation").GetProperty("uri").GetString());
        Assert.Equal("%SRCROOT%", location.GetProperty("artifactLocation").GetProperty("uriBaseId").GetString());
        Assert.Equal(ReviewSources.LineOf(after, "if(x > 0)"), location.GetProperty("region").GetProperty("startLine").GetInt32());
        Assert.False(result.TryGetProperty("suppressions", out _));

        var properties = run.GetProperty("properties");
        Assert.Equal("blocked", properties.GetProperty("commitfence/outcome").GetString());
        Assert.Equal(1, properties.GetProperty("commitfence/exitCode").GetInt32());
        Assert.False(properties.GetProperty("commitfence/quick").GetBoolean());
        Assert.Equal(FakeGit.IdOf("new"), properties.GetProperty("commitfence/commit").GetString());
        var provenance = Assert.Single(run.GetProperty("versionControlProvenance").EnumerateArray());
        Assert.Equal("https://example.invalid/origin", provenance.GetProperty("repositoryUri").GetString());
        Assert.Equal(FakeGit.IdOf("new"), provenance.GetProperty("revisionId").GetString());
        var hookInput = $"refs/heads/main {FakeGit.IdOf("new")} refs/heads/main {FakeGit.IdOf("old")}\n";
        var pushed = harness.RunWithInput(["review", "--hook", "pre-push", "origin", "https://example.invalid/origin", "--format", "sarif"], hookInput);
        var pushedRun = JsonElement.Parse(pushed.Output).GetProperty("runs")[0];
        Assert.Equal(FakeGit.IdOf("new"), pushedRun.GetProperty("versionControlProvenance")[0].GetProperty("revisionId").GetString());
        var invocation = Assert.Single(run.GetProperty("invocations").EnumerateArray());
        Assert.True(invocation.GetProperty("executionSuccessful").GetBoolean());
        Assert.Equal(1, invocation.GetProperty("exitCode").GetInt32());
        AssertNoPathOfThisMachine(harness, report.Output);
    }

    [Fact]
    public void AWarnedReviewReportsAWarningAndTheFindingSetAsideAsAnAcceptedSuppression()
    {
        using var harness = new ReviewHarness();
        var warn = ReviewSources.Team010.Replace("\"block\"", "\"warn\"", StringComparison.Ordinal);
        var after = ReviewSources.Class("Core", "public int Sign(int x)\n{\n    if(x > 0) { return 1; } " + _allow + "\n    if(x < 0) { return 2; }\n\n    return 0;\n}");
        AddChanges(harness, ReviewSources.Settings(warn), after);

        var report = harness.Run("review", "--base", "old", "--head", "new", "--format", "sarif");

        Assert.Equal(ExitCode.Passed, report.ExitCode);
        var run = Assert.Single(JsonElement.Parse(report.Output).GetProperty("runs").EnumerateArray());
        var results = run.GetProperty("results").EnumerateArray().ToList();
        Assert.Equal(2, results.Count);
        var warning = Assert.Single(results, item => !item.TryGetProperty("suppressions", out _));
        Assert.Equal("warning", warning.GetProperty("level").GetString());
        Assert.Equal(ReviewSources.LineOf(after, "if(x < 0)"), warning.GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32());
        var setAside = Assert.Single(results, item => item.TryGetProperty("suppressions", out _));
        var suppression = Assert.Single(setAside.GetProperty("suppressions").EnumerateArray());
        Assert.Equal("inSource", suppression.GetProperty("kind").GetString());
        Assert.Equal("accepted", suppression.GetProperty("status").GetString());
        Assert.Equal("generated code", suppression.GetProperty("justification").GetString());
        Assert.Equal(ReviewSources.LineOf(after, "commitfence:allow"), suppression.GetProperty("location").GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32());
        Assert.Equal("warned", run.GetProperty("properties").GetProperty("commitfence/outcome").GetString());
        Assert.True(run.GetProperty("invocations")[0].GetProperty("executionSuccessful").GetBoolean());
        AssertNoPathOfThisMachine(harness, report.Output);
    }

    [Fact]
    public void AnIncompleteQuickReviewSaysSoInItsInvocationAndNamesNoPathOfTheMachine()
    {
        using var harness = new ReviewHarness();
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), ReviewSources.Settings(ReviewSources.Team010));

        var report = harness.Run("review", "--files", "src/Missing.cs", "--quick", "--format", "sarif");

        Assert.Equal(ExitCode.Incomplete, report.ExitCode);
        var run = Assert.Single(JsonElement.Parse(report.Output).GetProperty("runs").EnumerateArray());
        var invocation = Assert.Single(run.GetProperty("invocations").EnumerateArray());
        Assert.False(invocation.GetProperty("executionSuccessful").GetBoolean());
        Assert.Equal(2, invocation.GetProperty("exitCode").GetInt32());
        var notification = Assert.Single(invocation.GetProperty("toolExecutionNotifications").EnumerateArray());
        Assert.StartsWith("src/Missing.cs:", notification.GetProperty("message").GetProperty("text").GetString(), StringComparison.Ordinal);
        var properties = run.GetProperty("properties");
        Assert.Equal("incomplete", properties.GetProperty("commitfence/outcome").GetString());
        Assert.Equal(2, properties.GetProperty("commitfence/exitCode").GetInt32());
        Assert.True(properties.GetProperty("commitfence/quick").GetBoolean());
        Assert.Contains("src/Missing.cs", properties.GetProperty("commitfence/coverage").GetProperty("entries")[0].GetProperty("what").GetString(), StringComparison.Ordinal);
        Assert.Empty(run.GetProperty("results").EnumerateArray());
        AssertNoPathOfThisMachine(harness, report.Output);
    }

    [Fact]
    public void ABlockedReviewThatCouldNotCoverEverythingStillSaysItIsIncomplete()
    {
        using var harness = new ReviewHarness();
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), ReviewSources.Settings(ReviewSources.Team010));
        Directory.CreateDirectory(Path.Combine(harness.RepositoryFolder, "src"));
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, _path), ReviewSources.Class("Core", ReviewSources.SignBad));

        var report = harness.Run("review", "--files", _path, "src/Missing.cs", "--format", "sarif");

        Assert.Equal(ExitCode.Blocked, report.ExitCode);
        var run = Assert.Single(JsonElement.Parse(report.Output).GetProperty("runs").EnumerateArray());
        Assert.Equal("blocked", run.GetProperty("properties").GetProperty("commitfence/outcome").GetString());
        var invocation = Assert.Single(run.GetProperty("invocations").EnumerateArray());
        Assert.False(invocation.GetProperty("executionSuccessful").GetBoolean());
        Assert.Equal(1, invocation.GetProperty("exitCode").GetInt32());
        var notification = Assert.Single(invocation.GetProperty("toolExecutionNotifications").EnumerateArray());
        Assert.StartsWith("src/Missing.cs:", notification.GetProperty("message").GetProperty("text").GetString(), StringComparison.Ordinal);
        Assert.Equal("error", notification.GetProperty("level").GetString());
        AssertNoPathOfThisMachine(harness, report.Output);
    }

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
    public void TextFromTheBuildOrGitLosesEveryAbsolutePathWhateverItsForm(string text, string expected)
    {
        var paths = PathsOfRepository();

        Assert.Equal(expected, paths.Clean(text));
        Assert.Equal("Use /api/users here", paths.CleanAuthored("Use /api/users here"));
        Assert.Equal("src/A.cs", paths.CleanAuthored("/work/repo/src/A.cs"));
    }

    [Theory]
    [InlineData("src/My Core.cs", "src/My%20Core.cs")]
    [InlineData("src/a\\b.cs", "src/a%5Cb.cs")]
    [InlineData("./src//Core.cs", "src/Core.cs")]
    [InlineData("/work/Repo/src/A.cs", null)]
    [InlineData("/work/repo/src/A.cs", null)]
    [InlineData("C:/work/repo/src/A.cs", null)]
    [InlineData("\\\\server\\share\\A.cs", null)]
    [InlineData("src/../../A.cs", null)]
    public void ALocationIsTheRepositoryRelativePathAsGitGivesItAndNeverAnotherFile(string file, string? expected)
    {
        Assert.Equal(expected, SarifPaths.RelativeUri(file));
    }

    [Fact]
    public void AnAcceptedSuppressionStaysOnItsResultWhenThePlaceOfTheCommentCannotBeGiven()
    {
        var finding = new Finding("CS0168", FindingSource.Compiler, Severity.Warn, "csharp", null, null, "/elsewhere/obj/Generated.cs", 4, 1, "unused", null, null);
        var result = new ReviewResult(ReviewOutcome.Clean, [], [], [], string.Empty, TimeSpan.Zero) { ExemptedFindings = [new ExemptedFinding(finding, 3, "generated code")] };
        var output = new StringWriter();

        new SarifReporter(output, "1.0.0", PathsOfRepository()).Write(result);

        var item = Assert.Single(JsonElement.Parse(output.ToString()).GetProperty("runs")[0].GetProperty("results").EnumerateArray());
        Assert.False(item.TryGetProperty("locations", out _));
        var suppression = Assert.Single(item.GetProperty("suppressions").EnumerateArray());
        Assert.Equal("accepted", suppression.GetProperty("status").GetString());
        Assert.Equal("generated code", suppression.GetProperty("justification").GetString());
        Assert.False(suppression.TryGetProperty("location", out _));
        Assert.DoesNotContain("elsewhere", output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://example.invalid/acme/app.git", "https://example.invalid/acme/app.git")]
    [InlineData("https://user:secret-token@example.invalid/acme/app.git", "https://example.invalid/acme/app.git")]
    [InlineData("git@example.invalid:acme/app.git", "ssh://example.invalid/acme/app.git")]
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

    [Fact]
    public void AReportThatCannotBeWrittenFailsAReviewThatWouldHavePassedAndSaysWhy()
    {
        using var harness = new ReviewHarness();
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), ReviewSources.Settings(ReviewSources.Team010));
        Directory.CreateDirectory(Path.Combine(harness.RepositoryFolder, "src"));
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, "src/Good.cs"), ReviewSources.Class("Core", ReviewSources.SignOk));
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, _path), ReviewSources.Class("Core", ReviewSources.SignBad));
        File.WriteAllText(Path.Combine(harness.RepositoryFolder, "blocker"), "a file where a folder is needed");

        var passed = harness.Run("review", "--files", "src/Good.cs", "--format", "sarif", "--output", "blocker/report.sarif");
        var blocked = harness.Run("review", "--files", _path, "--format", "sarif", "--output", "blocker/report.sarif");

        Assert.Equal(ExitCode.BadSettingsOrUsage, passed.ExitCode);
        Assert.Contains("blocker/report.sarif", passed.Error, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Blocked, blocked.ExitCode);
        Assert.Contains("blocker/report.sarif", blocked.Error, StringComparison.Ordinal);
    }

    private static SarifPaths PathsOfRepository()
    {
        var environment = new CommandEnvironment("/work/repo", "/program", "/program/commitfence", new StringReader(string.Empty), new StringWriter(), new StringWriter(), false);
        var empty = new ReviewResult(ReviewOutcome.Clean, [], [], [], string.Empty, TimeSpan.Zero);

        return SarifPaths.Of(empty, "/work/repo", environment);
    }

    private static void AssertNoPathOfThisMachine(ReviewHarness harness, string report)
    {
        foreach(var folder in new[] { harness.RepositoryFolder, harness.Scratch })
        {
            Assert.DoesNotContain(folder, report, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(folder.Replace('\\', '/'), report, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(folder.Replace("\\", "\\\\", StringComparison.Ordinal), report, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain("/program", report, StringComparison.Ordinal);
    }

    private static void AddChanges(ReviewHarness harness, string settings, string after)
    {
        harness.Fake.AddCommit("old", new Dictionary<string, string> { ["commitfence.json"] = settings });
        harness.Fake.AddCommit("new", new Dictionary<string, string> { ["commitfence.json"] = settings, [_path] = after }, "old");
    }
}
