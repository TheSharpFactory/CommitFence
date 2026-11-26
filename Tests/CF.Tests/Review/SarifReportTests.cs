using System.Text.Json;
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

        var root = JsonDocument.Parse(report.Output).RootElement;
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
        var run = Assert.Single(JsonDocument.Parse(report.Output).RootElement.GetProperty("runs").EnumerateArray());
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
        var run = Assert.Single(JsonDocument.Parse(report.Output).RootElement.GetProperty("runs").EnumerateArray());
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
