using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.App.Review;
using CF.App.Rules.Page;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// Review of the staged changes, and the way from a finding's code to the file on disk. The review is the test's; the file on disk is a
/// real one in a temporary folder.
/// </summary>
public sealed class ReviewStagedTests
{
    private readonly List<string> _sourceChanges = new List<string>();

    private static string Commit { get; } = "4f2a91c";

    /// <summary>
    /// The staged changes are reviewed on their own, a review that is no longer the staged files asks for a new one, nothing staged has
    /// nothing to run, and the check of what is staged says what it found.
    /// </summary>
    [AvaloniaFact]
    public async Task StagedChangesAreReviewedAndNothingStagedHasNothingToRun()
    {
        using(var host = new ReviewHost())
        {
            var stagedFiles = new StagedAnswer
            {
                Staged = new string[] { "src/a.cs", "src/b.cs" },
                UnstagedCount = 1,
                StagedFileHasUnstagedChanges = true,
                HeadCommit = Commit,
                IndexTree = "tree-1",
                BaseTree = "base-1"
            };
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[]
                {
                    Samples.Finding(new FindingSample
                    {
                        File = "src/a.cs",
                        Line = 3,
                        RuleId = "TEAM001",
                        Severity = Severity.Block
                    }),
                    Samples.Finding(new FindingSample
                    {
                        File = "src/b.cs",
                        Line = 4,
                        RuleId = "TEAM002",
                        Severity = Severity.Warn
                    })
                },
                Coverage = new Coverage[] { Samples.Reviewed("src/a.cs"), Samples.Reviewed("src/b.cs") },
                TreeReviewed = "tree-1",
                BaseTreeReviewed = "base-1",
                CommitReviewed = Commit + new string('0', 33)
            });

            host.Review.StagedNow = new FixedStagedAnswer(stagedFiles).Answer;
            host.Review.Result = new FixedReviewResult(result).Answer;
            var model = host.Model;

            // the first segment is the push, the second the staged changes; choosing one starts nothing
            var expectedChoices = new string[] { "The push", "Staged changes", "A folder", "Unstaged changes" };

            Assert.Equal(expectedChoices, LabelsOf(model.Choices));
            model.SelectedChoice = model.Choices[1];
            await model.RefreshAsync();
            Assert.Equal(VerdictKind.StagedReady, model.Verdict.Kind);
            Assert.Equal("2 files staged", model.Verdict.Heading);
            Assert.Equal("Not reviewed yet. Review them to see what the next commit would meet.", model.Verdict.Lead);
            var expectedFacts = new string[] { "On top of commit 4f2a91c", "2 files" };

            Assert.Equal(expectedFacts, SpokenOf(model.Verdict.Facts));
            var expectedFiles = new string[] { "a.cs", "b.cs" };

            Assert.Equal(expectedFiles, NamesOf(model.Verdict.StagedFiles));
            Assert.Empty(host.Review.Scopes);

            await host.RunAsync();
            Assert.Equal(ScopeKind.Staged, Assert.Single(host.Review.Scopes).Kind);
            Assert.Equal(VerdictKind.StagedFindings, model.Verdict.Kind);
            Assert.Equal("1 blocking finding in the staged changes", model.Verdict.Heading);
            Assert.Equal(string.Empty, model.Verdict.HeadingTail);
            var expectedCounts = new string[] { "1 finding would block it", "1 would only warn" };

            Assert.Equal(expectedCounts, TextsOf(model.Verdict.Counts));
            var expectedFirstFacts = new string[] { "On top of commit 4f2a91c", "2 files" };

            Assert.Equal(expectedFirstFacts, SpokenOf(model.Verdict.Facts).Take(2));
            Assert.True(model.Verdict.LeavesOutUncommitted);
            Assert.Equal("Changes in 1 file are not staged, so they are not part of this review.", model.Verdict.LeavesOutText);
            Assert.Equal("2 staged, 2 with findings", model.Panel.Head);
            var blocking = FirstBlockingFinding(model.FileGroups);

            Assert.NotNull(blocking);
            Assert.Equal("Would block", blocking.EffectWord);
            blocking.IsOpen = true;
            Assert.EndsWith(", where it blocks a push. Once committed, it would stop the push.", blocking.SourceLine, StringComparison.Ordinal);

            // the index moves on after the review: the run button asks for a new one, also when the same files are staged again
            Assert.True(model.ResultMatches);
            host.Review.StagedNow = new FixedStagedAnswer(stagedFiles).Answer;
            await model.RefreshAsync();
            Assert.False(model.StagedChanged);
            var movedOn = new StagedAnswer
            {
                Staged = new string[] { "src/a.cs", "src/b.cs" },
                UnstagedCount = 1,
                StagedFileHasUnstagedChanges = true,
                HeadCommit = Commit,
                IndexTree = "tree-2",
                BaseTree = "base-1"
            };

            host.Review.StagedNow = new FixedStagedAnswer(movedOn).Answer;
            await model.RefreshAsync();
            Assert.True(model.StagedChanged);
            Assert.Equal("Review now", model.Run.Text);

            // nothing is staged: no button to run, and a fact about what is not staged
            using(var empty = new ReviewHost())
            {
                var fiveUnstaged = new StagedAnswer
                {
                    Staged = Array.Empty<string>(),
                    UnstagedCount = 5,
                    StagedFileHasUnstagedChanges = false,
                    HeadCommit = Commit
                };

                empty.Review.StagedNow = new FixedStagedAnswer(fiveUnstaged).Answer;
                model = empty.Model;
                model.SelectedChoice = model.Choices[1];
                await model.RefreshAsync();

                Assert.Equal(VerdictKind.NothingStaged, model.Verdict.Kind);
                Assert.Equal("Nothing is staged", model.Verdict.Heading);
                Assert.Equal("git add", model.Verdict.LeadCode);
                Assert.Equal("5 files changed, none staged", model.Verdict.ContentLine);
                Assert.Equal("Stage files with git add and they show here, to review before you commit.", model.Verdict.Lead);
                Assert.True(model.Verdict.ShowsCheckAgain);
                Assert.False(model.Run.ShowsInBar);
                Assert.False(model.RunCommand.CanExecute(null));

                var nothingChanged = new StagedAnswer
                {
                    Staged = Array.Empty<string>(),
                    UnstagedCount = 0,
                    StagedFileHasUnstagedChanges = false,
                    HeadCommit = Commit
                };

                empty.Review.StagedNow = new FixedStagedAnswer(nothingChanged).Answer;
                model.SelectedChoice = model.Choices[0];
                model.SelectedChoice = model.Choices[1];
                await model.RefreshAsync();
                Assert.Equal("No file has changed since the last commit.", model.Verdict.ContentLine);

                // with no commit yet, the block does not speak of a last commit
                var noCommitYet = new StagedAnswer
                {
                    Staged = Array.Empty<string>(),
                    UnstagedCount = 0,
                    StagedFileHasUnstagedChanges = false,
                    HeadCommit = ""
                };

                empty.Review.StagedNow = new FixedStagedAnswer(noCommitYet).Answer;
                empty.Clock.Now = new DateTimeOffset(new DateTime(2026, 12, 10, 9, 5, 0, DateTimeKind.Local));
                await model.Check.AgainCommand.ExecuteAsync(null);
                Assert.Equal("No changes are staged for the first commit.", model.Verdict.ContentLine);

                // "Check again" says what it found: still nothing staged (said once), or why the index could not be read, with "Try again"
                Assert.Equal("Still nothing staged, 09:05.", model.Check.Note);

                // the note is only what its own lookup found: a lookup another one replaced says nothing, and any refresh or change of scope clears it
                using(var gate = new ManualResetEventSlim())
                {
                    empty.Review.StagedNow = new GatedStagedAnswer(gate, noCommitYet).Answer;
                    var superseded = model.Check.AgainCommand.ExecuteAsync(null);
                    var newer = model.RefreshAsync();

                    gate.Set();
                    await Task.WhenAll(superseded, newer);
                    Assert.False(model.Check.HasNote);

                    empty.Clock.Now = new DateTimeOffset(new DateTime(2026, 12, 10, 14, 7, 0, DateTimeKind.Local));
                    await model.Check.AgainCommand.ExecuteAsync(null);
                    Assert.Equal("Still nothing staged, 14:07.", model.Check.Note);
                    await model.RefreshAsync();
                    Assert.False(model.Check.HasNote);
                    await model.Check.AgainCommand.ExecuteAsync(null);
                    model.SelectedChoice = model.Choices[0];
                    Assert.False(model.Check.HasNote);
                    model.SelectedChoice = model.Choices[1];
                    await model.RefreshAsync();
                    var checkedAgain = new List<VerdictKind>();

                    model.Check.CheckedAgain += checkedAgain.Add;
                    empty.Review.StagedNow = new FixedStagedAnswer(StagedAnswer.Unknown("git did not answer.")).Answer;
                    await model.Check.AgainCommand.ExecuteAsync(null);
                    Assert.Equal(VerdictKind.StagedUnreadable, model.Verdict.Kind);
                    Assert.True(model.Verdict.ShowsTryAgain);
                    Assert.Equal("git did not answer.", model.Verdict.ProblemFirst);
                    Assert.Equal("Staged changes cannot be read", model.Verdict.Heading);
                    Assert.False(model.Check.HasNote);

                    // "Check again" reads the index again: ten files are staged now, and the block lists eight of them
                    var tenStaged = new StagedAnswer
                    {
                        Staged = TenStagedFiles(),
                        UnstagedCount = 0,
                        StagedFileHasUnstagedChanges = false,
                        HeadCommit = ""
                    };

                    empty.Review.StagedNow = new FixedStagedAnswer(tenStaged).Answer;
                    await model.Check.AgainCommand.ExecuteAsync(null);
                    Assert.Equal(VerdictKind.StagedReady, model.Verdict.Kind);
                    Assert.Equal(8, model.Verdict.StagedFiles.Count);
                    Assert.Equal("and 2 more", model.Verdict.MoreFiles);
                    Assert.Equal("Not reviewed yet. Review them to see what the next commit would meet.", model.Verdict.Lead);
                    Assert.Equal("For the first commit", model.Verdict.Facts[0].Spoken);
                    Assert.Equal("Review now", model.Run.Text);
                    Assert.True(model.RunCommand.CanExecute(null));
                    Assert.Equal(new List<VerdictKind> { VerdictKind.StagedUnreadable, VerdictKind.StagedReady }, checkedAgain);

                    // a staged review that could not finish says so, also when it found something
                    using(var unfinished = new ReviewHost())
                    {
                        var unfinishedResult = Samples.Result(new ResultSample
                        {
                            Outcome = ReviewOutcome.Incomplete,
                            Findings = new Finding[] { Samples.Finding(new FindingSample
                            {
                                File = "src/a.cs",
                                Line = 3,
                                RuleId = "TEAM001",
                                Severity = Severity.Warn
                            }) },
                            Coverage = new Coverage[] { Samples.Reviewed("src/a.cs") }
                        });

                        unfinished.Review.Result = new FixedReviewResult(unfinishedResult).Answer;
                        unfinished.Model.SelectedChoice = unfinished.Model.Choices[1];
                        await unfinished.RunAsync();
                        Assert.Equal(VerdictKind.Incomplete, unfinished.Model.Verdict.Kind);
                    }
                }
            }
        }
    }

    /// <summary>
    /// A finding opens its file in the editor at its own line when the file is as it was reviewed, at the line the code moved to,
    /// at the top of the file when the code is not found, and not at all when the file is gone.
    /// </summary>
    [AvaloniaFact]
    public async Task FindingOpensItsFileInTheEditorInThreeStates()
    {
        using(var host = new ReviewHost())
        {
            var folder = Path.Combine(host.RepositoryPath, "src", "Billing");

            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "PaymentGateway.cs");
            var reviewed = "using System;\n\nclass PaymentGateway\n{\n    void Charge()\n    {\n        Send();\n    }\n}\n";

            File.WriteAllText(path, reviewed);

            host.Review.PushScope = new FixedPushScope(MainBranchPush.Of(Commit)).Answer;
            var file = "src/Billing/PaymentGateway.cs";
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = file,
                    Line = 7,
                    RuleId = "TEAM001",
                    Severity = Severity.Block
                }) },
                Coverage = new Coverage[] { Samples.Reviewed(file) },
                Sources = new Dictionary<string, string>(StringComparer.Ordinal) { [file] = reviewed }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            var model = host.Model;

            model.EditorName = "Visual Studio Code";
            var opened = new OpenLineRequests();

            model.OpenLineRequested += opened.OnOpenLineRequested;
            await host.RunAsync();

            var finding = Assert.Single(Assert.Single(model.FileGroups).Findings);

            // the same file: the head says which version the lines are, and the button opens the finding's own line
            finding.IsOpen = true;
            Assert.Equal("Commit `4f2a91c` in this push.", finding.Source.HeadText);
            Assert.Equal("Same as on disk", finding.Source.CopyTag);
            Assert.Equal("Open at line 7", finding.Source.OpenSourceText);
            Assert.Equal("Open src/Billing/PaymentGateway.cs at line 7 in Visual Studio Code (Ctrl+O)", finding.Source.OpenSourceTip);
            finding.Source.OpenSourceCommand.Execute(null);
            Assert.Equal(new OpenLineRequest(path, 7), Assert.Single(opened.Requests));

            // the copy on disk has changed and the code is found again, further down
            File.WriteAllText(path, "// a new first line\n// and a second\n" + reviewed);
            finding.IsOpen = false;
            finding.IsOpen = true;
            Assert.Equal("Moved to line 9. Commit 4f2a91c in this push. Your copy on disk has changed since.", finding.Source.CopyNote);
            Assert.Equal("Open at line 9", finding.Source.OpenSourceText);

            // the code is not found: the button opens the file at its top, and the head says so
            File.WriteAllText(path, "class Other\n{\n}\n");
            finding.IsOpen = false;
            finding.IsOpen = true;
            Assert.Equal("Not found on disk. Commit 4f2a91c in this push. Your copy on disk has changed since, and this code was not found in it, so the file opens at the top.", finding.Source.CopyNote);
            Assert.Equal("Open the file", finding.Source.OpenSourceText);
            Assert.True(finding.Source.CanOpenSource);
            Assert.False(finding.Source.HasTwoNumbers);
            finding.Source.OpenSourceCommand.Execute(null);
            Assert.Equal(new OpenLineRequest(path, 1), opened.Last);

            // the file is gone: the action is to review again, and nothing can be opened
            File.Delete(path);
            finding.IsOpen = false;
            finding.IsOpen = true;
            Assert.Equal("Not on disk. Commit 4f2a91c in this push. PaymentGateway.cs is not on disk now. If you renamed or deleted it, commit that, then review again.", finding.Source.CopyNote);
            Assert.Equal("Commit `4f2a91c` in this push.", finding.Source.HeadText);
            Assert.True(finding.Source.ShowsReviewAgain);
            Assert.False(finding.Source.OpenSourceCommand.CanExecute(null));

            // no editor that takes a line: the button says so, and opens the file
            model.EditorName = null;
            Assert.Equal("Open the file", finding.Source.OpenSourceText);
            Assert.Equal("No editor that opens at a line was found.", finding.Source.OpenSourceTip);
        }
    }

    /// <summary>
    /// Reading the copy again after deletion raises the change for the missing-file tag.
    /// </summary>
    [AvaloniaFact]
    public void DeletingTheOpenFindingsFileNotifiesTheMissingTag()
    {
        using(var host = new ReviewHost())
        {
            var file = "Gateway.cs";
            var path = Path.Combine(host.RepositoryPath, file);
            var content = "class Gateway { }";

            File.WriteAllText(path, content);

            var finding = new FindingViewModel(new FindingParts
            {
                Finding = Samples.Finding(new FindingSample { File = file, Line = 1 }),
                Content = content,
                Rule = new RuleInfo(new RuleInfoParts()),
                Origin = new CodeOrigin(new CodeOriginParts { RepositoryRoot = host.RepositoryPath })
            })
            {
                IsOpen = true
            };

            finding.Source.PropertyChanged += OnSourceChanged;
            File.Delete(path);
            finding.Source.OpenSourceCommand.Execute(null);

            Assert.Contains(nameof(FindingSourceViewModel.TagIsGone), _sourceChanges);
        }
    }

    private void OnSourceChanged(object sender, PropertyChangedEventArgs change)
    {
        _sourceChanges.Add(change.PropertyName);
    }

    /// <summary>
    /// The headline of the staged changes counts what CommitFence found, not what git will do, and the tile and the chips under it
    /// say the rest.
    /// </summary>
    /// <param name="blocking">The number of findings that block.</param>
    /// <param name="warnings">The number of findings that only warn.</param>
    /// <param name="headline">The headline the screen is expected to show.</param>
    /// <param name="tile">The tile the screen is expected to show: the one for blocking findings, for warnings or for none.</param>
    [AvaloniaTheory]
    [InlineData(2, 1, "2 blocking findings in the staged changes", "Block")]
    [InlineData(0, 3, "No blocking findings in the staged changes", "Warn")]
    [InlineData(0, 0, "No blocking findings in the staged changes", "Clean")]
    public async Task TheStagedHeadlineSaysWhatCommitFenceFoundNotWhatGitWillDo(int blocking, int warnings, string headline, string tile)
    {
        using(var host = new ReviewHost())
        {
            var stagedFile = new StagedAnswer
            {
                Staged = new string[] { "src/a.cs" },
                UnstagedCount = 0,
                StagedFileHasUnstagedChanges = true,
                HeadCommit = Commit,
                IndexTree = "tree-1",
                BaseTree = "base-1"
            };
            var findings = new List<Finding>();

            for(var i = 0; i < blocking; i++)
            {
                findings.Add(Samples.Finding(new FindingSample
                {
                    File = "src/a.cs",
                    Line = 3 + i,
                    RuleId = "TEAM001",
                    Severity = Severity.Block
                }));
            }

            for(var i = 0; i < warnings; i++)
            {
                findings.Add(Samples.Finding(new FindingSample
                {
                    File = "src/a.cs",
                    Line = 20 + i,
                    RuleId = "TEAM002",
                    Severity = Severity.Warn
                }));
            }

            var outcome = blocking > 0 ? ReviewOutcome.Blocked : warnings > 0 ? ReviewOutcome.Warned : ReviewOutcome.Clean;
            var result = Samples.Result(new ResultSample
            {
                Outcome = outcome,
                Findings = findings,
                Coverage = new Coverage[] { Samples.Reviewed("src/a.cs") },
                TreeReviewed = "tree-1",
                BaseTreeReviewed = "base-1",
                CommitReviewed = Commit + new string('0', 33)
            });

            host.Review.StagedNow = new FixedStagedAnswer(stagedFile).Answer;
            host.Review.Result = new FixedReviewResult(result).Answer;
            host.Model.SelectedChoice = host.Model.Choices[1];
            await host.Model.RefreshAsync();
            await host.RunAsync();

            // the headline counts what CommitFence found; the counts of both kinds stay on the line of chips under it
            var verdict = host.Model.Verdict;

            Assert.Equal(headline, verdict.Heading);
            Assert.Equal(string.Empty, verdict.HeadingTail);
            Assert.Equal(tile == "Block", verdict.ShowsBlockTile);
            Assert.Equal(tile == "Warn", verdict.ShowsWarnTile);
            Assert.Equal(tile == "Clean", verdict.Kind == VerdictKind.StagedClean);
            if(warnings > 0)
                Assert.True(AnyCountEndsWith(verdict.Counts, "would only warn"));
        }
    }

    /// <summary>
    /// A warning of the staged changes names its number box by what it is, and a staged file that is gone from disk says what the
    /// commit would record.
    /// </summary>
    [AvaloniaFact]
    public async Task AStagedWarningNamesItsNumberBoxAndAStagedFileGoneFromDiskSaysWhatTheCommitWouldRecord()
    {
        using(var host = new ReviewHost())
        {
            var folder = Path.Combine(host.RepositoryPath, "src");

            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "Gateway.cs");
            var reviewed = "class Gateway\n{\n    void Charge()\n    {\n        Send();\n    }\n}\n";

            File.WriteAllText(path, reviewed);
            var file = "src/Gateway.cs";
            var stagedFile = new StagedAnswer
            {
                Staged = new string[] { file },
                UnstagedCount = 0,
                StagedFileHasUnstagedChanges = false,
                HeadCommit = Commit,
                IndexTree = "tree-1",
                BaseTree = "base-1"
            };
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Warned,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = file,
                    Line = 5,
                    RuleId = "TEAM001",
                    Severity = Severity.Warn
                }) },
                Coverage = new Coverage[] { Samples.Reviewed(file) },
                Sources = new Dictionary<string, string>(StringComparer.Ordinal) { [file] = reviewed },
                TreeReviewed = "tree-1",
                BaseTreeReviewed = "base-1",
                CommitReviewed = Commit + new string('0', 33)
            });

            host.Review.StagedNow = new FixedStagedAnswer(stagedFile).Answer;
            host.Review.Result = new FixedReviewResult(result).Answer;
            host.Model.SelectedChoice = host.Model.Choices[1];
            await host.Model.RefreshAsync();
            await host.RunAsync();

            var finding = Assert.Single(Assert.Single(host.Model.FileGroups).Findings);

            // a warning's number box takes the warning's colour and is named for what it is, with the copy it counts in
            File.WriteAllText(path, "// one\n// two\n" + reviewed);
            finding.IsOpen = true;
            var line = SingleBreakingLine(finding.Lines);

            Assert.True(line.IsWarning);
            Assert.False(line.IsBlocking);
            Assert.Equal("Warning at staged line 5, on disk line 7", line.SpokenNumbers);

            // a file deleted on disk can still be staged: a new review would find the same, so the head says what to do instead
            File.Delete(path);
            finding.IsOpen = false;
            finding.IsOpen = true;
            Assert.Equal("Not on disk. The staged copy, on top of commit 4f2a91c. Gateway.cs is not on disk now, but its staged copy is what the next commit would record. Stage the deletion or restore the file, then review again.", finding.Source.CopyNote);
        }
    }

    /// <summary>
    /// A copy on disk that differs only elsewhere says the file changed while the lines of the finding did not, in the staged changes
    /// and in the push.
    /// </summary>
    [AvaloniaFact]
    public async Task ACopyThatDiffersOnlyElsewhereSaysTheFileChangedWhileItsLinesDidNot()
    {
        using(var host = new ReviewHost())
        {
            var folder = Path.Combine(host.RepositoryPath, "src");

            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "Gateway.cs");
            var reviewed = "class Gateway\n{\n    void Charge()\n    {\n        Send();\n    }\n}\n";

            File.WriteAllText(path, reviewed);
            var file = "src/Gateway.cs";
            var stagedFile = new StagedAnswer
            {
                Staged = new string[] { file },
                UnstagedCount = 0,
                StagedFileHasUnstagedChanges = false,
                HeadCommit = Commit,
                IndexTree = "tree-1",
                BaseTree = "base-1"
            };
            var sample = new ResultSample
            {
                Outcome = ReviewOutcome.Warned,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = file,
                    Line = 5,
                    RuleId = "TEAM001",
                    Severity = Severity.Warn
                }) },
                Coverage = new Coverage[] { Samples.Reviewed(file) },
                Sources = new Dictionary<string, string>(StringComparer.Ordinal) { [file] = reviewed },
                TreeReviewed = "tree-1",
                BaseTreeReviewed = "base-1",
                CommitReviewed = Commit + new string('0', 33)
            };

            host.Review.PushScope = new FixedPushScope(MainBranchPush.Of(Commit)).Answer;
            host.Review.StagedNow = new FixedStagedAnswer(stagedFile).Answer;
            host.Review.Result = new SampledReviewResult(sample).Answer;

            // staged: a line added at the end of the file leaves the lines of the finding where they were
            host.Model.SelectedChoice = host.Model.Choices[1];
            await host.Model.RefreshAsync();
            await host.RunAsync();

            var staged = Assert.Single(Assert.Single(host.Model.FileGroups).Findings);

            staged.IsOpen = true;
            Assert.Equal("Same as on disk. The staged copy, on top of commit 4f2a91c.", staged.Source.CopyNote);
            File.WriteAllText(path, reviewed + "// a note\n");
            staged.IsOpen = false;
            staged.IsOpen = true;
            Assert.Equal("Same as on disk. The staged copy, on top of commit 4f2a91c. The file changed elsewhere since; these lines did not.", staged.Source.CopyNote);

            // the push says the same with its own copy
            host.Model.SelectedChoice = host.Model.Choices[0];
            await host.RunAsync();
            var pushed = Assert.Single(Assert.Single(host.Model.FileGroups).Findings);

            pushed.IsOpen = true;
            Assert.Equal("Same as on disk. Commit 4f2a91c in this push. The file changed elsewhere since; these lines did not.", pushed.Source.CopyNote);
        }
    }

    /// <summary>
    /// Code that moved shows the number it was reviewed at and the number it has on disk, and a line that is not matched on disk has no
    /// second number.
    /// </summary>
    [AvaloniaFact]
    public async Task MovedCodeShowsTheReviewedNumberAndTheNumberOnDisk()
    {
        using(var host = new ReviewHost())
        {
            var folder = Path.Combine(host.RepositoryPath, "src");

            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "Gateway.cs");
            var reviewed = "class Gateway\n{\n    void Charge()\n    {\n        Send();\n    }\n}\n";

            File.WriteAllText(path, reviewed);

            host.Review.PushScope = new FixedPushScope(MainBranchPush.Of(Commit)).Answer;
            var file = "src/Gateway.cs";
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = file,
                    Line = 5,
                    RuleId = "TEAM001",
                    Severity = Severity.Block
                }) },
                Coverage = new Coverage[] { Samples.Reviewed(file) },
                Sources = new Dictionary<string, string>(StringComparer.Ordinal) { [file] = reviewed }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            await host.RunAsync();

            var finding = Assert.Single(Assert.Single(host.Model.FileGroups).Findings);

            // the same copy: one number column
            finding.IsOpen = true;
            Assert.False(finding.Source.HasTwoNumbers);

            foreach(var line in finding.Lines)
            {
                Assert.False(line.TwoNumbers);
            }

            // two lines are added above: two columns, the number on disk is two more, and the finding's line is the one that is marked
            File.WriteAllText(path, "// one\n// two\n" + reviewed);
            finding.IsOpen = false;
            finding.IsOpen = true;
            Assert.True(finding.Source.HasTwoNumbers);
            Assert.Equal("Pushed", finding.Source.FirstNumberHead);

            foreach(var line in finding.Lines)
            {
                Assert.Equal(line.Number + 2, line.DiskNumber);
            }

            var breaking = SingleBreakingLine(finding.Lines);

            Assert.Equal(7, breaking.DiskNumber);
            Assert.Equal("Blocking finding at pushed line 5, on disk line 7", breaking.SpokenNumbers);

            // a line not matched on disk has no second number, and is not said to be gone
            File.WriteAllText(path, "// one\n// two\nclass Gateway\n{\n    void Charge2()\n    {\n        Send();\n    }\n}\n");
            finding.IsOpen = false;
            finding.IsOpen = true;
            var unmatched = SingleLineNumbered(finding.Lines, 3);

            Assert.Null(unmatched.DiskNumber);
            Assert.Equal("Pushed line 3, not matched on disk", unmatched.SpokenNumbers);
        }
    }

    /// <summary>
    /// A finding reads the file when it is opened and moves to the code only when the code is on disk once, and otherwise opens the
    /// file at the top.
    /// </summary>
    [AvaloniaFact]
    public async Task FindingReadsTheFileWhenItIsOpenedAndMovesOnlyToCodeThatIsThereOnce()
    {
        using(var host = new ReviewHost())
        {
            var folder = Path.Combine(host.RepositoryPath, "src");

            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "Gateway.cs");
            var reviewed = "class Gateway\n{\n    void Charge()\n    {\n        Send();\n    }\n}\n";

            File.WriteAllText(path, reviewed);

            host.Review.PushScope = new FixedPushScope(MainBranchPush.Of(Commit)).Answer;
            var file = "src/Gateway.cs";
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = file,
                    Line = 5,
                    RuleId = "TEAM001",
                    Severity = Severity.Block
                }) },
                Coverage = new Coverage[] { Samples.Reviewed(file) },
                Sources = new Dictionary<string, string>(StringComparer.Ordinal) { [file] = reviewed }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            var model = host.Model;

            model.EditorName = "Visual Studio Code";
            var opened = new OpenLineRequests();

            model.OpenLineRequested += opened.OnOpenLineRequested;
            await host.RunAsync();

            var finding = Assert.Single(Assert.Single(model.FileGroups).Findings);

            finding.IsOpen = true;

            // two lines are added above while the finding is open: the file is read again when the button is used
            File.WriteAllText(path, "// one\n// two\n" + reviewed);
            finding.Source.OpenSourceCommand.Execute(null);
            Assert.Equal(new OpenLineRequest(path, 7), Assert.Single(opened.Requests));

            // the same three lines are in two methods: nothing says which one the finding was in, so the file opens at the top
            File.WriteAllText(path, "class Gateway\n{\n    void Charge()\n    {\n        Send();\n    }\n\n    void Refund()\n    {\n        Send();\n    }\n}\n");
            finding.Source.OpenSourceCommand.Execute(null);
            Assert.Equal(new OpenLineRequest(path, 1), opened.Last);
            Assert.Equal("Found more than once on disk. Commit 4f2a91c in this push. Your copy on disk has changed since, and this code is found in it more than once, so the file opens at the top.", finding.Source.CopyNote);
            Assert.Equal("Open the file", finding.Source.OpenSourceText);
        }
    }

    /// <summary>
    /// The copy on disk is tagged the same, moved, not found, found several times, gone or not compared, by what the file holds.
    /// </summary>
    [Fact]
    public void TheCopyOnDiskIsTrulyTaggedSameMovedNotFoundSeveralGoneOrNotCompared()
    {
        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, "Gateway.cs");
            var reviewed = "class Gateway\n{\n    void Charge()\n    {\n        Send();\n    }\n}\n";

            // an edit elsewhere in the file leaves the code on its line: it is the same code
            File.WriteAllText(path, reviewed + "// a note at the end\n");

            Assert.Equal(SourceCopyState.Same, SourceCopy.Compare(reviewed, path, 5).State);

            // lines above push it down: it moved
            File.WriteAllText(path, "// one\n" + reviewed);
            var moved = SourceCopy.Compare(reviewed, path, 5);

            Assert.Equal(SourceCopyState.Found, moved.State);
            Assert.Equal(6, moved.Line);

            // it is not there, or it is there twice
            File.WriteAllText(path, "class Other\n{\n}\n");
            Assert.Equal(SourceCopyState.Lost, SourceCopy.Compare(reviewed, path, 5).State);
            File.WriteAllText(path, reviewed + reviewed);
            Assert.Equal(SourceCopyState.Ambiguous, SourceCopy.Compare(reviewed, path, 5).State);

            // no reviewed text: not compared, and it says why, while a file that is not there is gone
            var unread = SourceCopy.Compare(null, path, 5);

            Assert.Equal(SourceCopyState.NotCompared, unread.State);
            Assert.Equal(SourceCopy.ReviewedCopyMissing, unread.Reason);
            Assert.Equal(SourceCopyState.Gone, SourceCopy.Compare(reviewed, Path.Combine(folder.Path, "None.cs"), 5).State);

            // a folder where the file should be cannot be read, which is not the same as gone
            var blocked = SourceCopy.Compare(reviewed, folder.Path, 5);

            Assert.Equal(SourceCopyState.NotCompared, blocked.State);
            Assert.False(string.IsNullOrWhiteSpace(blocked.Reason));
        }
    }

    private static string[] TenStagedFiles()
    {
        var files = new List<string>();

        for(var number = 1; number <= 10; number++)
        {
            files.Add($"src/f{number}.cs");
        }

        return files.ToArray();
    }

    private static List<string> LabelsOf(IReadOnlyList<ReviewChoiceViewModel> choices)
    {
        var labels = new List<string>();

        foreach(var choice in choices)
        {
            labels.Add(choice.Label);
        }

        return labels;
    }

    private static List<string> SpokenOf(IReadOnlyList<FactViewModel> facts)
    {
        var spoken = new List<string>();

        foreach(var fact in facts)
        {
            spoken.Add(fact.Spoken);
        }

        return spoken;
    }

    private static List<string> NamesOf(IReadOnlyList<PathFileLine> files)
    {
        var names = new List<string>();

        foreach(var file in files)
        {
            names.Add(file.Name);
        }

        return names;
    }

    private static List<string> TextsOf(IReadOnlyList<CountPieceViewModel> counts)
    {
        var texts = new List<string>();

        foreach(var count in counts)
        {
            texts.Add(count.Text);
        }

        return texts;
    }

    private static bool AnyCountEndsWith(IReadOnlyList<CountPieceViewModel> counts, string ending)
    {
        foreach(var count in counts)
        {
            if(count.Text.EndsWith(ending, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static FindingViewModel FirstBlockingFinding(IReadOnlyList<FileGroupViewModel> groups)
    {
        foreach(var group in groups)
        {
            foreach(var finding in group.Findings)
            {
                if(finding.IsBlock)
                    return finding;
            }
        }

        return null;
    }

    private static CodeLineViewModel SingleBreakingLine(IReadOnlyList<CodeLineViewModel> lines)
    {
        var breaking = new List<CodeLineViewModel>();

        foreach(var line in lines)
        {
            if(line.IsBreaking)
                breaking.Add(line);
        }

        return Assert.Single(breaking);
    }

    private static CodeLineViewModel SingleLineNumbered(IReadOnlyList<CodeLineViewModel> lines, int number)
    {
        var matches = new List<CodeLineViewModel>();

        foreach(var line in lines)
        {
            if(line.Number == number)
                matches.Add(line);
        }

        return Assert.Single(matches);
    }
}