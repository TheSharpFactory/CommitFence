using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Prompts;
using CF.Core.Review;
using CF.Integration.Tests;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The findings of a review of the unstaged changes: the code head names the working copy the run read, the source line says what
/// the finding does to this review, the prompts name the unstaged changes, the Files panel counts the changed files, and a fix is
/// offered and checked against the file on disk as before. The other kinds of review keep their words.
/// </summary>
public sealed class UnstagedReviewFindingTests
{
    private static string File { get; } = "Gateway.cs";

    private static string Content { get; } = "namespace Billing;\n\nclass Gateway\n{\n    void Pay()\n    {\n    }\n}\n";

    private static string ReviewedAt { get; } = "10:42";

    private static string RegularOpening { get; } = "CommitFence, the code review that runs before a push in this repository, found ";

    private static string RegularClosing { get; } = "Change the code so that it follows the rule, and change nothing else. Do not silence the rule: no pragma, no allow comment, no change to .editorconfig or commitfence.json.";

    private static string UnstagedOpening { get; } = "CommitFence, reviewing the unstaged changes in this repository's working folder, found ";

    private static string UnstagedClosing { get; } = RegularClosing + " Then review the unstaged changes again before you stage them.";

    private static string UnstagedBlock { get; } =
        "TEAM010: Methods have bodies\n"
        + "The rule: Every method has a body.\n"
        + "It blocks: the review of the unstaged changes fails until it is fixed.\n"
        + "Where: Gateway.cs, line 5\n"
        + "What was found: A method needs a body.\n\n"
        + "Working-copy excerpt captured during review (the line is marked):\n"
        + "    3 | class Gateway\n"
        + "    4 | {\n"
        + ">   5 |     void Pay()\n"
        + "    6 |     {\n"
        + "    7 |     }";

    private static string RegularBlock { get; } =
        "TEAM010: Methods have bodies\n"
        + "The rule: Every method has a body.\n"
        + "It blocks a push.\n"
        + "Where: Gateway.cs, line 5\n"
        + "What was found: A method needs a body.\n\n"
        + "The code (the line is marked):\n"
        + "    3 | class Gateway\n"
        + "    4 | {\n"
        + ">   5 |     void Pay()\n"
        + "    6 |     {\n"
        + "    7 |     }";

    private FakeClipboard _clipboard;

    /// <summary>
    /// The code head of an unstaged finding names the working copy and the time the run read it, then says what the copy on disk did
    /// since: the same, moved with "Reviewed" over the first number column, or gone with the way back to a review. No word of it
    /// names a push, a staged copy or a commit.
    /// </summary>
    [AvaloniaFact]
    public void TheCodeHeadNamesTheWorkingCopyTheRunRead()
    {
        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, File);

            System.IO.File.WriteAllText(path, Content);
            var finding = Unstaged(folder.Path, ReviewedAt, Severity.Block);

            finding.IsOpen = true;
            Assert.Equal("Same as on disk", finding.Source.CopyTag);
            Assert.Equal("Your working copy, as reviewed at 10:42.", finding.Source.HeadText);
            Assert.Equal("Reviewed", finding.Source.FirstNumberHead);
            AssertNamesNoOtherCopy(finding.Source.CopyNote);

            System.IO.File.WriteAllText(path, "// one\n// two\n" + Content);
            finding.IsOpen = false;
            finding.IsOpen = true;
            Assert.Equal("Moved to line 7", finding.Source.CopyTag);
            Assert.Equal("Your working copy, as reviewed at 10:42. Your copy on disk has changed since the review.", finding.Source.HeadText);
            Assert.True(finding.Source.HasTwoNumbers);
            AssertNamesNoOtherCopy(finding.Source.CopyNote);

            System.IO.File.Delete(path);
            finding.Source.OpenSourceCommand.Execute(null);
            Assert.Equal("Not on disk. Your working copy, as reviewed at 10:42. Gateway.cs is not on disk now. If you renamed it, review again to find this code under its new name.", finding.Source.CopyNote);
            Assert.True(finding.Source.ShowsReviewAgain);
            Assert.False(finding.Source.OpenSourceCommand.CanExecute(null));
            AssertNamesNoOtherCopy(finding.Source.CopyNote);
        }
    }

    /// <summary>
    /// When the time of the run is not known, the head still names the working copy and makes up no time.
    /// </summary>
    [AvaloniaFact]
    public void WithoutATimeTheHeadNamesTheWorkingCopyAndNoTime()
    {
        using(var folder = new TestFolder())
        {
            System.IO.File.WriteAllText(Path.Combine(folder.Path, File), Content);
            var finding = Unstaged(folder.Path, string.Empty, Severity.Block);

            finding.IsOpen = true;
            Assert.Equal("Your working copy, as this review read it.", finding.Source.HeadText);
        }
    }

    /// <summary>
    /// An unstaged finding says what it does to this review, in the column of a review that stops no push.
    /// </summary>
    /// <param name="severity">What the finding does.</param>
    /// <param name="effect">The word of the effect column.</param>
    /// <param name="sourceLine">The source line of the open finding.</param>
    [AvaloniaTheory]
    [InlineData(Severity.Block, "Would block", "A team rule, written here, where it produces a blocking finding in this review.")]
    [InlineData(Severity.Warn, "Would warn", "A team rule, written here, where it produces a warning in this review.")]
    public void AnUnstagedFindingSaysWhatItDoesToThisReview(Severity severity, string effect, string sourceLine)
    {
        using(var folder = new TestFolder())
        {
            var finding = Unstaged(folder.Path, ReviewedAt, severity);

            Assert.Equal(effect, finding.EffectWord);
            Assert.Equal(100, finding.EffectWidth);
            Assert.Equal(sourceLine, finding.SourceLine);
        }
    }

    /// <summary>
    /// "Copy as a prompt" on an unstaged finding copies the prompt worded for the unstaged changes, with the working-copy excerpt;
    /// a finding of a result of another scope, or of one that does not say, copies the prompt it copied before.
    /// </summary>
    [AvaloniaFact]
    public async Task CopyAsAPromptIsWordedForTheScopeOfTheResult()
    {
        using(var folder = new TestFolder())
        {
            var expectedUnstaged = UnstagedOpening + "this. Fix it.\n\n" + UnstagedBlock + "\n\n" + UnstagedClosing;
            var expectedRegular = RegularOpening + "this. Fix it.\n\n" + RegularBlock + "\n\n" + RegularClosing;
            var unstagedClipboard = new FakeClipboard();
            var unstaged = Finding(folder.Path, ScopeKind.Unstaged, unstagedClipboard);

            await unstaged.Copy.CopyCommand.ExecuteAsync(null);

            Assert.Equal(expectedUnstaged, unstagedClipboard.Text);

            var stagedClipboard = new FakeClipboard();
            var staged = Finding(folder.Path, ScopeKind.Staged, stagedClipboard);

            await staged.Copy.CopyCommand.ExecuteAsync(null);

            Assert.Equal(expectedRegular, stagedClipboard.Text);

            var unsaidClipboard = new FakeClipboard();
            var unsaid = Finding(folder.Path, null, unsaidClipboard);

            await unsaid.Copy.CopyCommand.ExecuteAsync(null);

            Assert.Equal(expectedRegular, unsaidClipboard.Text);
        }
    }

    /// <summary>
    /// "Copy all as a prompt" takes the scope from the result: an unstaged result names the unstaged changes, also when nothing
    /// was found; a staged result copies what a result that does not say its scope copies.
    /// </summary>
    [Fact]
    public void CopyAllTakesTheScopeFromTheResult()
    {
        var finding = BlockingFinding();
        var rules = new Dictionary<Finding, RuleInfo> { [finding] = Rule() };
        var expectedUnstaged = UnstagedOpening + "1 thing in 1 file. Fix it.\n\n1 of 1\n" + UnstagedBlock + "\n\n" + UnstagedClosing;
        var expectedRegular = RegularOpening + "1 thing in 1 file. Fix it.\n\n1 of 1\n" + RegularBlock + "\n\n" + RegularClosing;

        var unstaged = new ReviewPrompt(Result(ScopeKind.Unstaged, finding), rules, null).Build();

        Assert.Equal(expectedUnstaged, unstaged);

        var staged = new ReviewPrompt(Result(ScopeKind.Staged, finding), rules, null).Build();
        var unsaid = new ReviewPrompt(Result(null, finding), rules, null).Build();

        Assert.Equal(expectedRegular, staged);
        Assert.Equal(expectedRegular, unsaid);

        var empty = new ReviewPrompt(Result(ScopeKind.Unstaged, null), new Dictionary<Finding, RuleInfo>(), null).Build();

        Assert.Equal("CommitFence found nothing to fix in the unstaged changes.", empty);
    }

    /// <summary>
    /// The Files panel of an unstaged review counts the changed files it covered and keeps the files with findings in its rows, as a
    /// staged review does; the staged head keeps its words.
    /// </summary>
    [AvaloniaFact]
    public void TheFilesPanelCountsTheChangedFiles()
    {
        using(var folder = new TestFolder())
        {
            var finding = Unstaged(folder.Path, ReviewedAt, Severity.Block);
            var groups = new List<FileGroupViewModel> { new FileGroupViewModel(File, new List<FindingViewModel> { finding }, true) };
            var result = Covering(ScopeKind.Unstaged, new List<Finding> { BlockingFinding() });
            var panel = new ReviewPanelRows(result, groups, Ignore).Build(ReviewKind.Unstaged, null);

            Assert.Equal("3 changed, 1 with findings", panel.Head);
            Assert.Equal(3, panel.Files.Count);
            Assert.Equal("3 staged, 1 with findings", new ReviewPanelRows(result, groups, Ignore).Build(ReviewKind.Staged, null).Head);

            var clean = Covering(ScopeKind.Unstaged, new List<Finding>());

            Assert.Equal("3 changed, none with findings", new ReviewPanelRows(clean, new List<FileGroupViewModel>(), Ignore).Build(ReviewKind.Unstaged, null).Head);
        }
    }

    /// <summary>
    /// The rows of an unstaged result carry the time of the run, its scope and its kind to each finding, and a fixable finding is
    /// offered its fix from the file on disk as before, worded for a review that stops no push.
    /// </summary>
    [AvaloniaFact]
    public async Task TheRowsCarryTheRunToTheFindingAndOfferItsFix()
    {
        using(var scratch = new TestFolder())
        {
            using(var host = new ReviewHost())
            {
                var fixture = new FixReviewFixture(scratch.Path);
                var clipboard = new FakeClipboard();

                host.Model.Clipboard = clipboard;
                Directory.CreateDirectory(fixture.Repository.WorkFolder);
                System.IO.File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);
                var finding = await FixableRow(host, fixture);

                Assert.True(finding.IsUnstagedReview);
                Assert.Equal("Would block", finding.EffectWord);
                Assert.StartsWith($"Your working copy, as reviewed at {LocalTimeOf(Samples.Now)}.", finding.Source.HeadText, StringComparison.Ordinal);
                Assert.True(finding.OffersFix);
                Assert.EndsWith("every IDE0011 in this file.", finding.ReachText, StringComparison.Ordinal);

                await finding.Copy.CopyCommand.ExecuteAsync(null);
                Assert.Contains("reviewing the unstaged changes", clipboard.Text, StringComparison.Ordinal);

                // the file changes between the preview and the fix: nothing is written, and the file stays as it is now
                System.IO.File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.WithLinesAboveTheSecondPlace);
                await finding.ApplyFixCommand.ExecuteAsync(null);

                Assert.False(finding.IsFixed);
                Assert.Equal("Nothing was written to your file: it changed after the fix was prepared.", finding.FixNoticeText);
                Assert.Equal(FixReviewFixture.WithLinesAboveTheSecondPlace, System.IO.File.ReadAllBytes(fixture.PathToSource));
            }
        }
    }

    /// <summary>
    /// A fix made from a copy on disk that is no longer the working copy the run read is not offered, and the finding says to review
    /// again, not to stage or commit.
    /// </summary>
    [AvaloniaFact]
    public async Task AFixFromAnotherCopyThanTheOneReviewedIsNotOffered()
    {
        using(var scratch = new TestFolder())
        {
            using(var host = new ReviewHost())
            {
                var fixture = new FixReviewFixture(scratch.Path) { ReadsTheFileOnDisk = true };

                Directory.CreateDirectory(fixture.Repository.WorkFolder);
                System.IO.File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.WithLinesAboveTheSecondPlace);
                var finding = await FixableRow(host, fixture);

                Assert.False(finding.OffersFix);
                Assert.True(finding.IsExcerptStale);
                Assert.Equal("Your copy on disk changed after the review. Review again to prepare a fix for this finding.", finding.FixNoticeText);
                Assert.Equal(FixReviewFixture.WithLinesAboveTheSecondPlace, System.IO.File.ReadAllBytes(fixture.PathToSource));
            }
        }
    }

    private static async Task<FindingViewModel> FixableRow(ReviewHost host, FixReviewFixture fixture)
    {
        var rows = new ReviewFindingRows(host.Model, Samples.Folder(fixture.Repository.WorkFolder), fixture, host.ShownRules.Add);
        var result = UnstagedFixtureResult(fixture);
        var rules = new Dictionary<Finding, RuleInfo>();

        foreach(var each in result.Findings)
        {
            rules.Add(each, new RuleInfo(new RuleInfoParts { Source = FindingSource.CodeRule, Title = "Add braces", Prompt = new PromptRule("Add braces", null) }));
        }

        rows.RememberReviewTime(ReviewKind.Unstaged, Samples.Now);
        var groups = rows.BuildGroups(new FileGroupsRequest { Result = result, Rules = rules, Kind = ReviewKind.Unstaged });
        var finding = Assert.Single(Assert.Single(groups).Findings);

        Assert.True(finding.IsOpen);
        await finding.Preparation;

        return finding;
    }

    /// <summary>
    /// The fixture's blocking braces finding, as a review of the unstaged changes reports it: with its scope, its repository and
    /// the definition of its rule.
    /// </summary>
    private static ReviewResult UnstagedFixtureResult(FixReviewFixture fixture)
    {
        var whole = fixture.Result();
        var finding = whole.Findings[0];

        return new ReviewResult
        {
            Outcome = ReviewOutcome.Blocked,
            Scope = ScopeKind.Unstaged,
            Findings = new List<Finding> { finding },
            Coverage = whole.Coverage,
            Skipped = Array.Empty<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.FromSeconds(1),
            Sources = whole.Sources,
            Repository = fixture.Repository,
            ReviewedRules = new Dictionary<Finding, ReviewedRule> { [finding] = whole.RuleOf(finding) }
        };
    }

    private static string LocalTimeOf(DateTimeOffset time)
    {
        return time.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    private static void AssertNamesNoOtherCopy(string text)
    {
        Assert.DoesNotContain("push", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("staged", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("commit", text, StringComparison.OrdinalIgnoreCase);
    }

    private static FindingViewModel Unstaged(string repository, string reviewedAt, Severity severity)
    {
        var finding = Samples.Finding(new FindingSample { File = File, Line = 5, RuleId = "TEAM010", Severity = severity, Message = "A method needs a body." });

        return new FindingViewModel(new FindingParts
        {
            Finding = finding,
            FileFindings = new List<Finding> { finding },
            Content = Content,
            Rule = Rule(),
            IsFolderReview = true,
            Scope = ScopeKind.Unstaged,
            Origin = new CodeOrigin(new CodeOriginParts { Kind = ReviewKind.Unstaged, Commit = string.Empty, RepositoryRoot = repository, EditorName = NoEditor })
            {
                ReviewedAt = reviewedAt
            }
        })
        {
            IsUnstagedReview = true
        };
    }

    private FindingViewModel Finding(string repository, ScopeKind? scope, FakeClipboard clipboard)
    {
        var finding = BlockingFinding();
        var rule = Rule();

        _clipboard = clipboard;

        return new FindingViewModel(new FindingParts
        {
            Finding = finding,
            FileFindings = new List<Finding> { finding },
            Content = Content,
            Rule = rule,
            IsFolderReview = true,
            Scope = scope,
            Clipboard = CurrentClipboard,
            Origin = new CodeOrigin(new CodeOriginParts { Kind = ReviewKind.Unstaged, RepositoryRoot = repository, EditorName = NoEditor })
        });
    }

    private ITextClipboard CurrentClipboard()
    {
        return _clipboard;
    }

    private static Finding BlockingFinding()
    {
        return Samples.Finding(new FindingSample { File = File, Line = 5, RuleId = "TEAM010", Severity = Severity.Block, Message = "A method needs a body." });
    }

    private static RuleInfo Rule()
    {
        return new RuleInfo(new RuleInfoParts
        {
            Source = FindingSource.CodeRule,
            Title = "Methods have bodies",
            Prompt = new PromptRule("Methods have bodies", "Every method has a body.")
        });
    }

    private static ReviewResult Result(ScopeKind? scope, Finding finding)
    {
        var findings = new List<Finding>();

        if(finding != null)
            findings.Add(finding);

        return new ReviewResult
        {
            Outcome = finding == null ? ReviewOutcome.Clean : ReviewOutcome.Blocked,
            Scope = scope,
            Findings = findings,
            Coverage = new List<Coverage> { Samples.Reviewed(File) },
            Skipped = new List<string>(),
            Summary = string.Empty,
            Sources = new Dictionary<string, string>(StringComparer.Ordinal) { [File] = Content }
        };
    }

    private static ReviewResult Covering(ScopeKind scope, List<Finding> findings)
    {
        return new ReviewResult
        {
            Outcome = findings.Count == 0 ? ReviewOutcome.Clean : ReviewOutcome.Blocked,
            Scope = scope,
            Findings = findings,
            Coverage = new List<Coverage> { Samples.Reviewed(File), Samples.Reviewed("Ledger.cs"), Samples.Reviewed("Totals.cs") },
            Skipped = new List<string>(),
            Summary = string.Empty
        };
    }

    private static string NoEditor()
    {
        return null;
    }

    private static void Ignore(FileGroupViewModel group)
    {
    }
}