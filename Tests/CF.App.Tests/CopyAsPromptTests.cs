using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.Core.Findings;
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
    private static string Opening { get; } = "CommitFence, the code review that runs before a push in this repository, found ";
    private static string Closing { get; } = "Change the code so that it follows the rule, and change nothing else. Do not silence the rule: no pragma, no allow comment, no change to .editorconfig or commitfence.json.";

    private static string FirstFindingBlock { get; } =
        "TEAM001: No braces around a single-line if\n"
        + "The rule: For if statement, where statements in body is 1 and body fits on one line is true, require braces is false.\n"
        + "It blocks a push.\n"
        + "Where: src/Billing/InvoiceTotals.cs, line 9\n"
        + "What was found: No braces around a single-line if\n\n"
        + "The code (the line is marked):\n"
        + "     7 |         var sum = 0;\n"
        + "     8 |         foreach(var line in lines)\n"
        + ">    9 |             if(line > 0) { sum += line; }\n"
        + "    10 | \n"
        + "    11 |         return sum;";

    private static string SecondFindingBlock { get; } =
        "TEAM002: Methods are documented\n"
        + "The rule: For method, require documentation present is true.\n"
        + "It only warns.\n"
        + "Where: src/Billing/InvoiceTotals.cs, line 5\n"
        + "What was found: A method needs a documentation comment.\n\n"
        + "The code (the line is marked):\n"
        + "    3 | public sealed class InvoiceTotals\n"
        + "    4 | {\n"
        + ">   5 |     public int Total(int[] lines)\n"
        + "    6 |     {\n"
        + "    7 |         var sum = 0;";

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
            var expected = Opening + "this. Fix it.\n\n" + FirstFindingBlock + "\n\n" + Closing;

            Assert.Equal(expected, clipboard.Text);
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
            var expected = Opening + "2 things in 1 file. Fix them.\n\n1 of 2\n" + FirstFindingBlock + "\n\n2 of 2\n" + SecondFindingBlock + "\n\n" + Closing;

            Assert.True(host.Model.CanCopyAll);
            Assert.Equal(expected, clipboard.Text);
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
            Sources = new Dictionary<string, string>(StringComparer.Ordinal) { [ReviewedFile] = Source }
        });
    }
}