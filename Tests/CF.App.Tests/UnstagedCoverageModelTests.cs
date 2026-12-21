using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The model of the unstaged review's coverage and run button. A file the review could not check is "Could not be checked" with its
/// reason as a sentence, "Not checked" in the panel, and counted as a file; the failure of the review's scope, told by Core's mark and
/// never by its name, is no file, keeps the tool's words, and never reads as clean. The run button stays in the bar in every state,
/// and a rerun names the result it holds in a cue that the bar can show.
/// </summary>
public sealed class UnstagedCoverageModelTests
{
    private static TimeSpan Wait { get; } = TimeSpan.FromSeconds(60);

    private static string Ledger { get; } = "src/Billing/Ledger.cs";

    private static string Gateway { get; } = "src/Billing/Gateway.cs";

    private static string ChangedWhileRead { get; } = "not judged: it changed while the review read it; review again";

    private static string ChangedWhileReadBody { get; } = "It changed while the review read it; review again.";

    private static string ScopeReason { get; } = "the unstaged changes could not be read: git stopped while it listed the changes";

    /// <summary>
    /// A review that checked every file lists them all, counts them all, and lists no reason.
    /// </summary>
    [Fact]
    public void ANormalResultListsEveryFileAndNoReason()
    {
        var result = Unstaged(ReviewOutcome.Clean, new List<Finding>(), Samples.Reviewed(Ledger), Samples.Reviewed(Gateway));
        var panel = Panel(result);
        var verdict = ReviewVerdicts.DescribeUnstaged(result, Samples.Now);

        Assert.Equal("2 changed, none with findings", panel.Head);
        Assert.Equal(2, panel.Files.Count);
        Assert.False(ReviewReasonsViewModel.OfUnstaged(result, null).HasAny);
        Assert.Equal(VerdictKind.UnstagedClean, verdict.Kind);
        Assert.True(HasFact(verdict, "2 files"));
    }

    /// <summary>
    /// A blocking review with one file it could not check: the count piece, the reason heading and body, the line above the reasons,
    /// and the panel's row all say "checked", in one sentence that is not the tool's code.
    /// </summary>
    [Fact]
    public void AFileThatCouldNotBeCheckedIsWordedAsChecked()
    {
        var findings = new List<Finding> { Blocking(Gateway) };
        var result = Unstaged(ReviewOutcome.Blocked, findings, Samples.Reviewed(Gateway), Samples.NotReviewed(Ledger, ChangedWhileRead));
        var reasons = ReviewReasonsViewModel.OfUnstaged(result, null);
        var row = RowOf(Panel(result), Ledger);
        var verdict = ReviewVerdicts.DescribeUnstaged(result, Samples.Now);

        var reason = Assert.Single(reasons.All);

        Assert.Equal(ReviewReasonsViewModel.FileNotCheckedLine, reasons.Line);
        Assert.Equal("Could not be checked", reason.Failed);
        Assert.Equal(Ledger, reason.About);
        Assert.Equal(ChangedWhileReadBody, reason.Message);
        Assert.True(reason.IsProse);
        Assert.True(reason.IsOpen);
        Assert.Equal("Could not be checked, src/Billing/Ledger.cs, expanded", reason.SpokenName);

        Assert.True(row.IsNotReviewed);
        Assert.Equal("Not checked", row.NotReviewedLabel);
        Assert.Equal(ChangedWhileReadBody, row.NotReviewedReason);
        Assert.Equal("src/Billing/Ledger.cs, could not be checked: " + ChangedWhileReadBody, row.SpokenName);

        Assert.True(HasCount(verdict, "1 file could not be checked"));
        Assert.True(HasFact(verdict, "2 files"));
    }

    /// <summary>
    /// The failure of the review's scope alone: no file in the panel or the facts, the tool's words in the code box, a line that names
    /// what the list holds, and an incomplete verdict, never a clean or an empty one.
    /// </summary>
    [Fact]
    public void AScopeFailureAloneNamesNoFileAndIsNotClean()
    {
        var result = Unstaged(ReviewOutcome.Incomplete, new List<Finding>(), Coverage.ForReviewScope(ScopeReason));
        var panel = Panel(result);
        var reasons = ReviewReasonsViewModel.OfUnstaged(result, null);
        var verdict = ReviewVerdicts.DescribeUnstaged(result, Samples.Now);

        var reason = Assert.Single(reasons.All);

        Assert.Empty(ReviewFileRows.FilePaths(result));
        Assert.Empty(panel.Files);
        Assert.Equal("0 changed, none with findings", panel.Head);

        Assert.Equal(ReviewReasonsViewModel.NotCheckedLine, reasons.Line);
        Assert.Equal("The unstaged changes could not be read", reason.Failed);
        Assert.Equal("git stopped while it listed the changes", reason.Message);
        Assert.False(reason.IsProse);

        Assert.Equal(VerdictKind.Incomplete, verdict.Kind);
        Assert.False(HasFactWithIcon(verdict, "file"));
    }

    /// <summary>
    /// The scope's failure and a file the review could not check: the panel lists the files only, the scope's reason keeps its own
    /// heading and code box beside the file's sentence, and the line says the list holds more than files.
    /// </summary>
    [Fact]
    public void AScopeFailureBesideAFileListsOnlyTheFile()
    {
        var result = Unstaged(ReviewOutcome.Incomplete, new List<Finding>(), Samples.Reviewed(Gateway), Coverage.ForReviewScope(ScopeReason), Samples.NotReviewed(Ledger, ChangedWhileRead));
        var panel = Panel(result);
        var reasons = ReviewReasonsViewModel.OfUnstaged(result, null);

        Assert.Equal(2, panel.Files.Count);
        Assert.Equal("2 changed, none with findings", panel.Head);
        Assert.True(RowOf(panel, Ledger).IsNotReviewed);
        Assert.True(RowOf(panel, Gateway).IsClean);
        Assert.DoesNotContain(Coverage.ReviewScope, ReviewFileRows.FilePaths(result));

        Assert.Equal(ReviewReasonsViewModel.NotCheckedLine, reasons.Line);
        Assert.Equal(2, reasons.All.Count);
        Assert.False(reasons.All[0].IsProse);
        Assert.Equal("The unstaged changes could not be read", reasons.All[0].Failed);
        Assert.True(reasons.All[0].IsOpen);
        Assert.True(reasons.All[1].IsProse);
        Assert.Equal("Could not be checked", reasons.All[1].Failed);
        Assert.False(reasons.All[1].IsOpen);
    }

    /// <summary>
    /// A file whose path is the scope's report name stays a file: it has its row, its reason and its place in the count, while the
    /// scope's own failure beside it stays out of all three.
    /// </summary>
    [Fact]
    public void AFileNamedLikeTheScopeStaysAFile()
    {
        var literal = new Coverage(Coverage.ReviewScope, CoverageStatus.Failed, ChangedWhileRead);
        var findings = new List<Finding> { Blocking(Gateway) };
        var result = Unstaged(ReviewOutcome.Blocked, findings, Samples.Reviewed(Gateway), Coverage.ForReviewScope(ScopeReason), literal);
        var row = RowOf(Panel(result), Coverage.ReviewScope);
        var reasons = ReviewReasonsViewModel.OfUnstaged(result, null);
        var verdict = ReviewVerdicts.DescribeUnstaged(result, Samples.Now);

        Assert.Equal(new List<string> { Coverage.ReviewScope, Gateway }, ReviewFileRows.FilePaths(result));
        Assert.Equal("Not checked", row.NotReviewedLabel);
        Assert.Equal(ChangedWhileReadBody, row.NotReviewedReason);

        Assert.Equal(2, reasons.All.Count);
        Assert.False(reasons.All[0].IsProse);
        Assert.True(reasons.All[1].IsProse);
        Assert.Equal(Coverage.ReviewScope, reasons.All[1].About);

        Assert.True(HasCount(verdict, "1 file could not be checked"));
        Assert.True(HasFact(verdict, "2 files"));
    }

    /// <summary>
    /// A staged review labels the unchecked file "Not reviewed" and counts both reasons. The scope entry
    /// stays among the file paths.
    /// </summary>
    [Fact]
    public void AStagedReviewLabelsItsUncheckedFileAndCountsItsReasons()
    {
        var result = new ReviewResult
        {
            Outcome = ReviewOutcome.Incomplete,
            Findings = new List<Finding>(),
            Coverage = new List<Coverage> { Coverage.ForReviewScope(ScopeReason), Samples.NotReviewed(Ledger, ChangedWhileRead) },
            Skipped = new List<string>(),
            Summary = string.Empty
        };
        var row = RowOf(new ReviewPanelRows(result, new List<FileGroupViewModel>(), Ignore).Build(ReviewKind.Staged, null), Ledger);
        var reasons = ReviewReasonsViewModel.Of(result, null);

        Assert.Contains(Coverage.ReviewScope, ReviewFileRows.FilePaths(result));
        Assert.Equal("Not reviewed", row.NotReviewedLabel);
        Assert.Equal(ChangedWhileRead, row.NotReviewedReason);
        Assert.Equal("2 reasons", reasons.Line);
        Assert.False(reasons.All[1].IsProse);
        Assert.Equal("Not judged", reasons.All[1].Failed);
    }

    /// <summary>
    /// The sentence of a file not checked: the words after "not judged: ", or any other reason whole; the first letter raised, and a
    /// full stop only after a letter or a digit.
    /// </summary>
    /// <param name="reason">Core's reason.</param>
    /// <param name="body">The sentence the page shows.</param>
    [Theory]
    [InlineData("not judged: it changed while the review read it; review again", "It changed while the review read it; review again.")]
    [InlineData("cannot be read: access is denied", "Cannot be read: access is denied.")]
    [InlineData("read in part: code switched by a symbol may not have been judged", "Read in part: code switched by a symbol may not have been judged.")]
    [InlineData("not judged: the parser stopped (line 4)", "The parser stopped (line 4)")]
    [InlineData("not judged: it is 2", "It is 2.")]
    [InlineData("", "")]
    public void TheBodyOfAFileNotCheckedIsASentence(string reason, string body)
    {
        Assert.Equal(body, ReasonViewModel.CheckedBody(reason));
    }

    /// <summary>
    /// The run button of the unstaged review is the bar's before the first run, while it runs and after: the head holds none, and the
    /// first run shows its verdict in the head of the rows. The pre-run head names the scope, the fact a result opens with, and that it
    /// is not reviewed yet. Choosing the unstaged changes says so to what is bound to it.
    /// </summary>
    [AvaloniaFact]
    public async Task TheRunButtonStaysInTheBarInEveryUnstagedState()
    {
        using(var host = new ReviewHost())
        {
            var review = host.Model;
            var changes = new ChangeNames();
            var answer = new FixedAnswer(Unstaged(ReviewOutcome.Clean, new List<Finding>(), Samples.Reviewed(Gateway)));

            host.Review.Result = answer.Answer;
            review.PropertyChanged += changes.Record;
            review.SelectedChoice = review.Choices[3];

            Assert.Contains(nameof(ReviewViewModel.IsUnstagedChosen), changes.Names);
            Assert.Equal(VerdictKind.UnstagedReady, review.Verdict.Kind);
            Assert.Equal("Unstaged changes", review.Verdict.Heading);
            Assert.StartsWith("Not reviewed yet.", review.Verdict.Lead, StringComparison.Ordinal);
            Assert.Equal("git add", review.Verdict.LeadCode);
            Assert.True(HasFactWithIcon(review.Verdict, "unstaged"));
            Assert.False(review.Verdict.HasButton);
            AssertInBar(review.Run, "Review now");
            Assert.True(review.Run.IsMain);
            Assert.True(review.Run.ShowsResultEmpty);

            using(var gate = new ManualResetEventSlim())
            {
                var run = StartHeldRun(host, gate);

                AssertInBar(review.Run, "Reviewing");
                Assert.True(review.Run.IsMain);
                Assert.False(review.Run.ShowsResultEmpty);
                Assert.False(review.Run.ShowsEmptyBlock);
                Assert.Equal(string.Empty, review.PreviousUnstagedResultCue);

                gate.Set();
                await run;
            }

            AssertInBar(review.Run, "Review again");
            Assert.True(review.HasResult);
        }
    }

    /// <summary>
    /// A rerun names the result it holds in a cue that is the start of the strip's words, with the time that result was reviewed; the
    /// cue is gone when the run ends.
    /// </summary>
    [AvaloniaFact]
    public async Task ARerunNamesTheHeldResultInTheCue()
    {
        using(var host = new ReviewHost())
        {
            var review = host.Model;
            var answer = new FixedAnswer(Unstaged(ReviewOutcome.Clean, new List<Finding>(), Samples.Reviewed(Gateway)));

            host.Review.Result = answer.Answer;
            review.SelectedChoice = review.Choices[3];
            await host.RunAsync();
            var reviewedAt = host.Clock.Now.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);

            using(var gate = new ManualResetEventSlim())
            {
                host.Clock.Now = host.Clock.Now.AddMinutes(5);
                var run = StartHeldRun(host, gate);

                Assert.True(review.ShowsPreviousUnstagedResult);
                Assert.Equal("Showing the review from " + reviewedAt, review.PreviousUnstagedResultCue);
                Assert.StartsWith(review.PreviousUnstagedResultCue + " until", review.PreviousUnstagedResultText, StringComparison.Ordinal);
                AssertInBar(review.Run, "Reviewing");

                gate.Set();
                await run;
            }

            Assert.Equal(string.Empty, review.PreviousUnstagedResultCue);
            Assert.Equal(string.Empty, review.PreviousUnstagedResultText);
            AssertInBar(review.Run, "Review again");
        }
    }

    private static void AssertInBar(ReviewRunViewModel run, string text)
    {
        Assert.True(run.ShowsInBar);
        Assert.False(run.ShowsInHead);
        Assert.False(run.ShowsInBlock);
        Assert.Equal(text, run.Text);
    }

    private static Task StartHeldRun(ReviewHost host, ManualResetEventSlim gate)
    {
        host.Review.Entered.Reset();
        host.Review.Gate = gate;
        var run = host.Model.RunCommand.ExecuteAsync(null);

        Assert.True(host.Review.Entered.Wait(Wait));

        return run;
    }

    private static ReviewResult Unstaged(ReviewOutcome outcome, List<Finding> findings, params Coverage[] coverage)
    {
        var entries = new List<Coverage>();

        foreach(var entry in coverage)
        {
            entries.Add(entry);
        }

        return new ReviewResult
        {
            Outcome = outcome,
            Scope = ScopeKind.Unstaged,
            Findings = findings,
            Coverage = entries,
            Skipped = new List<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.FromSeconds(1.5)
        };
    }

    private static Finding Blocking(string file)
    {
        return Samples.Finding(new FindingSample { File = file, Line = 5, RuleId = "TEAM010", Severity = Severity.Block, Message = "A method needs a body." });
    }

    private static ReviewPanelViewModel Panel(ReviewResult result)
    {
        return new ReviewPanelRows(result, new List<FileGroupViewModel>(), Ignore).Build(ReviewKind.Unstaged, null);
    }

    private static PanelFileViewModel RowOf(ReviewPanelViewModel panel, string path)
    {
        foreach(var file in panel.Files)
        {
            if(string.CompareOrdinal(file.Path, path) == 0)
                return file;
        }

        Assert.Fail("no row for " + path);

        return null;
    }

    private static bool HasCount(VerdictViewModel verdict, string text)
    {
        foreach(var count in verdict.Counts)
        {
            if(string.CompareOrdinal(count.Text, text) == 0)
                return true;
        }

        return false;
    }

    private static bool HasFact(VerdictViewModel verdict, string text)
    {
        foreach(var fact in verdict.Facts)
        {
            if(string.CompareOrdinal(fact.Text, text) == 0)
                return true;
        }

        return false;
    }

    private static bool HasFactWithIcon(VerdictViewModel verdict, string iconKey)
    {
        foreach(var fact in verdict.Facts)
        {
            if(string.CompareOrdinal(fact.IconKey, iconKey) == 0)
                return true;
        }

        return false;
    }

    private static void Ignore(FileGroupViewModel group)
    {
    }

    /// <summary>The review's answer to every scope it is asked about.</summary>
    private sealed class FixedAnswer
    {
        private readonly ReviewResult _result;

        public FixedAnswer(ReviewResult result)
        {
            _result = result;
        }

        public ReviewResult Answer(ReviewScope scope)
        {
            return _result;
        }
    }

    /// <summary>The names of the properties a model said had changed.</summary>
    private sealed class ChangeNames
    {
        public List<string> Names { get; } = new List<string>();

        public void Record(object sender, PropertyChangedEventArgs args)
        {
            Names.Add(args.PropertyName);
        }
    }
}