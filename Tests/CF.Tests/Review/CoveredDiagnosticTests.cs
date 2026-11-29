using System;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A team rule on a compiler warning replaces exactly the plain warning it was made from: the one with the same
/// identifier, place and message, whatever the letter case of the path where the file system ignores it.
/// </summary>
public sealed class CoveredDiagnosticTests
{
    [Fact]
    public void ARuleReplacesOnlyTheWarningWithItsOwnMessage()
    {
        var run = new ReviewRun();

        run.AddFindings(new[]
        {
            CompilerWarning("src/Api.cs", "Use A"),
            CompilerWarning("src/Api.cs", "Use B"),
            RuleFinding("src/Api.cs", "Use A")
        });

        run.ApplyPolicies(Strictness.Standard);

        var findings = run.ToResult(TimeSpan.Zero).Findings;

        Assert.Equal(2, findings.Count);
        Assert.Contains(findings, finding => finding.RuleId == "CR25-4");
        var plain = Assert.Single(findings, finding => finding.RuleId == "CS0618");

        Assert.Equal("Use B", plain.Message);
    }

    [Fact]
    public void ARuleReplacesTheWarningWhosePathDiffersOnlyInLetterCaseWhereTheFileSystemIgnoresCase()
    {
        var run = new ReviewRun();

        run.AddFindings(new[]
        {
            CompilerWarning("src/api.cs", "Use A"),
            RuleFinding("src/Api.cs", "Use A")
        });

        run.ApplyPolicies(Strictness.Standard);

        var findings = run.ToResult(TimeSpan.Zero).Findings;

        if(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            var only = Assert.Single(findings);

            Assert.Equal("CR25-4", only.RuleId);
        }
        else
        {
            Assert.Equal(2, findings.Count);
        }
    }

    private static Finding CompilerWarning(string file, string message)
    {
        return new Finding("CS0618", FindingSource.Compiler, Severity.Warn, "csharp", "App", "net11.0", file, 5, 9, message, null, null);
    }

    private static Finding RuleFinding(string file, string coveredMessage)
    {
        return new Finding("CR25-4", FindingSource.CodeRule, Severity.Block, "csharp", "App", "net11.0", file, 5, 9, "No obsolete calls", null, null)
        {
            CoveredRuleId = "CS0618",
            CoveredMessage = coveredMessage
        };
    }
}