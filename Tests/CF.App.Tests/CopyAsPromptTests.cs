using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.Core.Findings;
using CF.Core.Prompts;
using CF.Core.Review;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The two buttons of the Review screen that put a prompt for an AI coding agent on the clipboard: what they copy is what the
/// body's writer gives, and they say "Copied" until the time is up.
/// </summary>
public sealed class CopyAsPromptTests
{
    private static string ReviewedFile { get; } = "src/Billing/InvoiceTotals.cs";
    private static string Source { get; } = "namespace Billing;\n\npublic sealed class InvoiceTotals\n{\n    public int Total(int[] lines)\n    {\n        var sum = 0;\n        foreach(var line in lines)\n            if(line > 0) { sum += line; }\n\n        return sum;\n    }\n}\n";

    /// <summary>
    /// Copy as a prompt puts the writer's text for that finding on the clipboard, says "Copied", and goes back to its own name when the time is up.
    /// </summary>
    [AvaloniaFact]
    public async Task CopyAsAPromptPutsTheWritersTextForThatFindingOnTheClipboard()
    {
        using(var host = new ReviewHost())
        {
            var clipboard = new FakeClipboard();

            host.Model.Clipboard = clipboard;
            var result = Result(Samples.Finding(new FindingSample
            {
                File = ReviewedFile,
                Line = 9,
                RuleId = "TEAM001",
                Severity = Severity.Block,
                Message = "No braces around a single-line if"
            }));

            host.Review.Result = new FixedReviewResult(result).Answer;
            await host.RunAsync();

            var group = Assert.Single(host.Model.FileGroups);
            var finding = Assert.Single(group.Findings);

            await finding.Copy.CopyCommand.ExecuteAsync(null);

            Assert.Equal(AgentPrompt.ForFinding(result.Findings[0], RuleOf(host, "TEAM001"), Source), clipboard.Text);
            Assert.Equal("Copied", finding.Copy.SpokenName);
            finding.Copy.EndCopied();
            Assert.Equal("Copy as a prompt", finding.Copy.SpokenName);
        }
    }

    /// <summary>
    /// Copy all as a prompt puts the prompt for the whole review on the clipboard, and is absent on a clean review.
    /// </summary>
    [AvaloniaFact]
    public async Task CopyAllAsAPromptPutsThePromptForTheWholeReviewOnTheClipboardAndIsAbsentOnACleanReview()
    {
        using(var host = new ReviewHost())
        {
            var clipboard = new FakeClipboard();

            host.Model.Clipboard = clipboard;
            await host.RunAsync();

            Assert.False(host.Model.CanCopyAll);

            var result = Result(
                Samples.Finding(new FindingSample
                {
                    File = ReviewedFile,
                    Line = 9,
                    RuleId = "TEAM001",
                    Severity = Severity.Block,
                    Message = "No braces around a single-line if"
                }),
                Samples.Finding(new FindingSample
                {
                    File = ReviewedFile,
                    Line = 5,
                    RuleId = "TEAM002",
                    Severity = Severity.Warn,
                    Message = "A method needs a documentation comment."
                }));

            host.Review.Result = new FixedReviewResult(result).Answer;
            await host.RunAsync();
            await host.Model.CopyAll.CopyCommand.ExecuteAsync(null);

            var rules = new Dictionary<string, PromptRule>(System.StringComparer.Ordinal) { ["TEAM001"] = RuleOf(host, "TEAM001"), ["TEAM002"] = RuleOf(host, "TEAM002") };

            Assert.True(host.Model.CanCopyAll);
            Assert.Equal(AgentPrompt.ForReview(result.Findings, result.Sources, rules, false), clipboard.Text);
            Assert.Equal("Copied", host.Model.CopyAll.SpokenName);
        }
    }

    private static ReviewResult Result(params Finding[] findings)
    {
        return Samples.Result(new ResultSample
        {
            Outcome = ReviewOutcome.Blocked,
            Findings = findings,
            Coverage = new Coverage[] { Samples.Reviewed(ReviewedFile) },
            Sources = new Dictionary<string, string>(System.StringComparer.Ordinal) { [ReviewedFile] = Source }
        });
    }

    private static PromptRule RuleOf(ReviewHost host, string id)
    {
        return PromptRule.Of(host.Rules.ShowRule(Path.Combine(host.RepositoryPath, "commitfence.json"), id));
    }
}