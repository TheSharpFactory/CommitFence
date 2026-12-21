using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Prompts;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The prompt for a review of the unstaged changes names that scope and never speaks of a push, while every other scope
/// keeps the wording of a review before a push.
/// </summary>
public sealed class UnstagedPromptTests
{
    private static string Opening { get; } = "CommitFence, reviewing the unstaged changes in this repository's working folder, found ";
    private static string Closing { get; } = "Change the code so that it follows the rule, and change nothing else. Do not silence the rule: no pragma, no allow comment, no change to .editorconfig or commitfence.json. Then review the unstaged changes again before you stage them.";
    private static string PushOpening { get; } = "CommitFence, the code review that runs before a push in this repository, found ";
    private static string PushClosing { get; } = "Change the code so that it follows the rule, and change nothing else. Do not silence the rule: no pragma, no allow comment, no change to .editorconfig or commitfence.json.";
    private static string Source { get; } = "line 1\nline 2\nline 3\nline 4\nline 5\n";

    /// <summary>
    /// A review of the unstaged changes that found nothing says so for that scope, and says when it could not check
    /// everything.
    /// </summary>
    [Fact]
    public void NothingFoundNamesTheUnstagedChanges()
    {
        var clean = AgentPrompt.ForReview(Request(new List<Finding>(), false, null));
        var incomplete = AgentPrompt.ForReview(Request(new List<Finding>(), true, null));
        var failed = AgentPrompt.ForReview(Request(new List<Finding>(), false, FailedCoverage()));

        Assert.Equal("CommitFence found nothing to fix in the unstaged changes.", clean);
        Assert.Equal("CommitFence found nothing to fix in the unstaged changes, but it could not check everything.", incomplete);
        Assert.Equal("CommitFence found nothing to fix in the unstaged changes, but it could not check everything.\n\nWhat in the unstaged changes could not be checked:\n- src/Broken.cs: it could not be read", failed);
    }

    /// <summary>
    /// The prompt for one blocking finding says it blocks the review of the unstaged changes, shows the code as the
    /// working folder holds it, and never names a push.
    /// </summary>
    [Fact]
    public void OneBlockingFindingBlocksTheUnstagedReview()
    {
        var prompt = AgentPrompt.ForFinding(Finding("src/Totals.cs", Severity.Block), new PromptRule("No braces", null), Source, ScopeKind.Unstaged);

        Assert.Equal(Opening + "this. Fix it.\n\nTEAM010: No braces\nIt blocks: the review of the unstaged changes fails until it is fixed.\nWhere: src/Totals.cs, line 3\nWhat was found: No braces here\n\nWorking-copy excerpt captured during review (the line is marked):\n    1 | line 1\n    2 | line 2\n>   3 | line 3\n    4 | line 4\n    5 | line 5\n\n" + Closing, prompt);
        Assert.DoesNotContain("push", prompt, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The prompt for one warning says it does not make the review fail, and nothing in it says the warning blocks.
    /// </summary>
    [Fact]
    public void OneWarningSaysItDoesNotBlock()
    {
        var prompt = AgentPrompt.ForFinding(Finding("src/Totals.cs", Severity.Warn), null, null, ScopeKind.Unstaged);

        Assert.Equal(Opening + "this. Fix it.\n\nTEAM010\nIt only warns: on its own it does not make the review of the unstaged changes fail.\nWhere: src/Totals.cs, line 3\nWhat was found: No braces here\n\n" + Closing, prompt);
        Assert.DoesNotContain("It blocks", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("push", prompt, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A whole review of the unstaged changes with a block and a warning words each finding by its severity, and an
    /// incomplete review says so even when no coverage entry names what was missed.
    /// </summary>
    /// <param name="isIncomplete">Whether the review could not check everything.</param>
    /// <param name="hasCoverage">Whether a failed coverage entry names what could not be checked.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WholeReviewWordsEachFindingForTheUnstagedChanges(bool isIncomplete, bool hasCoverage)
    {
        var findings = new List<Finding> { Finding("src/A.cs", Severity.Block), Finding("src/B.cs", Severity.Warn) };

        var prompt = AgentPrompt.ForReview(Request(findings, isIncomplete, hasCoverage ? FailedCoverage() : null));

        Assert.StartsWith(Opening + "2 things in 2 files. Fix them.\n\n1 of 2\nTEAM010\nIt blocks: the review of the unstaged changes fails until it is fixed.\nWhere: src/A.cs, line 3\n", prompt, StringComparison.Ordinal);
        Assert.Contains("2 of 2\nTEAM010\nIt only warns: on its own it does not make the review of the unstaged changes fail.\nWhere: src/B.cs, line 3\n", prompt, StringComparison.Ordinal);
        Assert.Contains("Working-copy excerpt captured during review (the line is marked):\n", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("push", prompt, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(isIncomplete && !hasCoverage, prompt.EndsWith(Closing + "\n\nCommitFence could not check all of the unstaged changes.", StringComparison.Ordinal));
        Assert.Equal(hasCoverage, prompt.EndsWith(Closing + "\n\nWhat in the unstaged changes could not be checked:\n- src/Broken.cs: it could not be read", StringComparison.Ordinal));
        Assert.Equal(!isIncomplete, prompt.EndsWith(Closing, StringComparison.Ordinal));
    }

    /// <summary>
    /// Every scope other than the unstaged changes gets the wording of a review before a push.
    /// </summary>
    /// <param name="scope">A scope that is not the unstaged changes.</param>
    [Theory]
    [InlineData(ScopeKind.Push)]
    [InlineData(ScopeKind.Staged)]
    [InlineData(ScopeKind.Range)]
    [InlineData(ScopeKind.WholeFolder)]
    public void OtherScopesKeepThePushWording(ScopeKind scope)
    {
        var finding = Finding("src/Totals.cs", Severity.Block);
        var rule = new PromptRule("No braces", null);
        var findings = new List<Finding> { finding, Finding("src/B.cs", Severity.Warn) };
        var scoped = new ReviewPromptRequest
        {
            Findings = findings,
            SourceOf = TotalsSourceOf,
            RuleOf = NoBracesRuleOf,
            IsIncomplete = true,
            Scope = scope
        };
        var emptyClean = new ReviewPromptRequest
        {
            Findings = new List<Finding>(),
            SourceOf = TotalsSourceOf,
            RuleOf = NoBracesRuleOf,
            IsIncomplete = false,
            Scope = scope
        };
        var emptyIncomplete = new ReviewPromptRequest
        {
            Findings = new List<Finding>(),
            SourceOf = TotalsSourceOf,
            RuleOf = NoBracesRuleOf,
            IsIncomplete = true,
            Scope = scope
        };
        var expectedBlock =
            "TEAM010: No braces\n"
            + "It blocks a push.\n"
            + "Where: src/Totals.cs, line 3\n"
            + "What was found: No braces here\n\n"
            + "The code (the line is marked):\n"
            + "    1 | line 1\n"
            + "    2 | line 2\n"
            + ">   3 | line 3\n"
            + "    4 | line 4\n"
            + "    5 | line 5";
        var expectedSingle = PushOpening + "this. Fix it.\n\n" + expectedBlock + "\n\n" + PushClosing;
        var expectedReview =
            PushOpening + "2 things in 2 files. Fix them.\n\n"
            + "1 of 2\n"
            + expectedBlock + "\n\n"
            + "2 of 2\n"
            + "TEAM010: No braces\n"
            + "It only warns.\n"
            + "Where: src/B.cs, line 3\n"
            + "What was found: No braces here\n\n"
            + PushClosing;

        var block = AgentPrompt.Block(finding, rule, Source, scope);
        var single = AgentPrompt.ForFinding(finding, rule, Source, scope);
        var review = AgentPrompt.ForReview(scoped);

        Assert.Equal(expectedBlock, block);
        Assert.Equal(expectedSingle, single);
        Assert.Equal(expectedReview, review);
        Assert.Equal("CommitFence found nothing to fix.", AgentPrompt.ForReview(emptyClean));
        Assert.Equal("CommitFence found nothing to fix, but it could not check everything.", AgentPrompt.ForReview(emptyIncomplete));
    }

    private static ReviewPromptRequest Request(IReadOnlyList<Finding> findings, bool isIncomplete, IReadOnlyList<Coverage> coverage)
    {
        return new ReviewPromptRequest
        {
            Findings = findings,
            SourceOf = UnstagedSourceOf,
            RuleOf = NoRule,
            IsIncomplete = isIncomplete,
            Coverage = coverage,
            Scope = ScopeKind.Unstaged
        };
    }

    private static string UnstagedSourceOf(Finding finding)
    {
        if(string.CompareOrdinal(finding.File, "src/A.cs") == 0 || string.CompareOrdinal(finding.File, "src/B.cs") == 0)
            return Source;

        return null;
    }

    private static string TotalsSourceOf(Finding finding)
    {
        if(string.CompareOrdinal(finding.File, "src/Totals.cs") == 0)
            return Source;

        return null;
    }

    private static PromptRule NoRule(Finding finding)
    {
        return null;
    }

    private static PromptRule NoBracesRuleOf(Finding finding)
    {
        if(string.CompareOrdinal(finding.RuleId, "TEAM010") == 0)
            return new PromptRule("No braces", null);

        return null;
    }

    private static List<Coverage> FailedCoverage()
    {
        return new List<Coverage>
        {
            new Coverage("src/Fine.cs", CoverageStatus.Reviewed, string.Empty),
            new Coverage("src/Broken.cs", CoverageStatus.Failed, "it could not be read")
        };
    }

    private static Finding Finding(string file, Severity severity)
    {
        return new Finding
        {
            RuleId = "TEAM010",
            Source = FindingSource.CodeRule,
            Severity = severity,
            Language = "csharp",
            File = file,
            Line = 3,
            Column = 1,
            Message = "No braces here"
        };
    }
}