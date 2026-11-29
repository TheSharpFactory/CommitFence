using System;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A team rule on a compiler warning replaces exactly the plain warning it was made from: the one with the same
/// identifier, place and message, whatever the letter case of the path where the file system ignores it.
/// </summary>
public sealed class CoveredDiagnosticTests
{
    /// <summary>
    /// A covering team rule suppresses only the matching compiler warning and leaves other warnings at the same place.
    /// </summary>
    [Fact]
    public void ARuleReplacesOnlyTheWarningWithItsOwnMessage()
    {
        var run = new ReviewRun();

        run.AddFindings(new Finding[]
        {
            CompilerWarning("src/Api.cs", "Use A"),
            CompilerWarning("src/Api.cs", "Use B"),
            RuleFinding("src/Api.cs", "Use A")
        });

        run.ApplyPolicies(Strictness.Standard);

        var findings = run.ToResult(TimeSpan.Zero).Findings;

        Assert.Equal(2, findings.Count);
        Assert.True(ReviewResults.HasFinding(findings, "CR25-4"));
        var plain = ReviewResults.SingleFinding(findings, "CS0618");

        Assert.Equal("Use B", plain.Message);
    }

    /// <summary>
    /// Matching a covered warning ignores file path casing only on case-insensitive file systems.
    /// </summary>
    [Fact]
    public void ARuleReplacesTheWarningWhosePathDiffersOnlyInLetterCaseWhereTheFileSystemIgnoresCase()
    {
        var run = new ReviewRun();

        run.AddFindings(new Finding[]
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
        return new Finding
        {
            RuleId = "CS0618",
            Source = FindingSource.Compiler,
            Severity = Severity.Warn,
            Language = "csharp",
            Project = "App",
            TargetFramework = "net11.0",
            File = file,
            Line = 5,
            Column = 9,
            Message = message
        };
    }

    private static Finding RuleFinding(string file, string coveredMessage)
    {
        return new Finding
        {
            RuleId = "CR25-4",
            Source = FindingSource.CodeRule,
            Severity = Severity.Block,
            Language = "csharp",
            Project = "App",
            TargetFramework = "net11.0",
            File = file,
            Line = 5,
            Column = 9,
            Message = "No obsolete calls",
            CoveredRuleId = "CS0618",
            CoveredMessage = coveredMessage
        };
    }
}