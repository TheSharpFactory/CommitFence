using System;
using System.Collections.Generic;
using System.IO;
using CF.Cli.Console;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// How the plain report writes the rules that were not run.
/// </summary>
public sealed class PlainReportNotRunTests
{
    private static ReviewResult ResultOf(params Coverage[] rules)
    {
        var skipped = new List<string>();

        foreach(var rule in rules)
        {
            skipped.Add($"{rule.What.AsSpan(Coverage.RuleNamePrefix.Length).ToString()} was not run: {rule.Reason}");
        }

        return new ReviewResult
        {
            Outcome = ReviewOutcome.Incomplete,
            Findings = new List<Finding>(),
            Coverage = rules,
            Skipped = skipped,
            Summary = "the summary",
            Duration = TimeSpan.Zero
        };
    }

    private static Coverage NotRun(string ruleId, string reason)
    {
        return new Coverage(Coverage.RuleNamePrefix + ruleId, CoverageStatus.Skipped, reason, CoverageKind.Rule);
    }

    private static string Print(ReviewResult result)
    {
        using(var writer = new StringWriter { NewLine = "\n" })
        {
            new PlainTextReporter(writer, countByRule: false).Write(result);
            return writer.ToString();
        }
    }

    /// <summary>Rules that share a reason are one line that names them all; a rule with another reason keeps its own.</summary>
    [Fact]
    public void RulesWithTheSameReasonAreOneLineAndAnotherReasonKeepsItsLine()
    {
        var result = ResultOf(NotRun("CR03-1", "the build fails"), NotRun("CR09-4", "the SDK is missing"), NotRun("CR03-2", "the build fails"), NotRun("ARCH001", "the build fails"));

        var printed = Print(result);

        Assert.Equal("not run: 3 rules were not run (CR03-1, CR03-2, ARCH001): the build fails\nnot run: CR09-4 was not run: the SDK is missing\nthe summary\n", printed);
    }
}