using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.Cli.Commands;
using CF.Composition;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The Review screen as a run: the push it asks for, what it shows for a known answer of the review, the one run at a time, the
/// reasons a review cannot run, the folder review and the way back to the review of each scope. The review itself is a double
/// that records what it was asked and answers what the test says.
/// </summary>
public sealed class ReviewScreenTests
{
    /// <summary>
    /// The review the screen asks for is the one the pre-push hook and the preview of the command line ask for, and where there is
    /// nothing to push it says why.
    /// </summary>
    /// <param name="situation">The state of the repository the push is made from.</param>
    [Theory]
    [InlineData("published branch")]
    [InlineData("unpublished branch")]
    [InlineData("no remote")]
    [InlineData("detached head")]
    public async Task PushPreviewUsesHookScope(string situation)
    {
        var git = new FakeGit { HeadCommit = Samples.Commit('a') };
        var hasRemote = situation != "no remote";

        if(hasRemote)
            git.Remotes.Add("origin");

        git.RemoteAddresses["origin"] = "https://example.com/r.git";
        var remoteObject = new string('0', 40);
        var branch = "main";

        if(situation == "published branch")
        {
            git.FollowedBranch = new BranchUpstream("origin", "refs/heads/main");
            git.TrackingCommits["refs/remotes/origin/main"] = Samples.Commit('b');
            remoteObject = Samples.Commit('b');
        }
        else if(situation == "unpublished branch")
        {
            git.Branch = "feature";
            branch = "feature";
        }
        else
        {
            git.Branch = hasRemote ? null : branch;
        }

        var finder = new PushScopeFinder(git);
        var result = Samples.Result(new ResultSample
        {
            Outcome = ReviewOutcome.Blocked,
            Findings = new Finding[] { Samples.Finding(new FindingSample
            {
                File = "a.cs",
                Line = 3,
                RuleId = "TEAM001",
                Severity = Severity.Block
            }) },
            Coverage = new Coverage[] { Samples.Reviewed("a.cs") }
        });
        var review = new FakeReviewService
        {
            PushScope = finder.Find,
            Result = new FixedReviewResult(result).Answer
        };
        var hookInput = $"refs/heads/{branch} {Samples.Commit('a')} refs/heads/{branch} {remoteObject}\n";

        var preview = Run(review, string.Empty, "review", "--push");

        using(var host = new ReviewHost())
        {
            host.Review.PushScope = finder.Find;
            host.Review.Result = review.Result;
            await host.RunAsync();

            if(situation == "no remote" || situation == "detached head")
            {
                var reason = situation == "no remote" ? "no remote" : "detached";

                Assert.Equal(ExitCode.BadSettingsOrUsage, preview.ExitCode);
                Assert.Empty(review.Scopes);

                // the capitals of the message are not what the test is about, so the words are found without regard to them
                Assert.Contains(reason, preview.Output, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(VerdictKind.NoPush, host.Model.Verdict.Kind);
                Assert.Contains(reason, host.Model.Verdict.Lead, StringComparison.OrdinalIgnoreCase);
                Assert.Empty(host.Review.Scopes);
                return;
            }

            var hook = Run(review, hookInput, "review", "--hook", "pre-push", "origin", "https://example.com/r.git");

            Assert.Equal(2, review.Scopes.Count);
            Assert.Equal(FactsOf(review.Scopes[1]), FactsOf(review.Scopes[0]));
            Assert.Equal(FactsOf(review.Scopes[1]), FactsOf(Assert.Single(host.Review.Scopes)));
            Assert.Equal(ExitCode.Blocked, hook.ExitCode);
            Assert.Equal(hook.ExitCode, preview.ExitCode);
            Assert.Equal(VerdictKind.Refused, host.Model.Verdict.Kind);
            var pushed = Assert.Single(review.Scopes[0].PushedRefs.Refs);

            Assert.Equal($"refs/heads/{branch}", pushed.RemoteRef);
            Assert.Equal(situation == "unpublished branch", pushed.IsNewOnRemote);
        }
    }

    /// <summary>
    /// A push that is refused, only warned about, clean or incomplete shows the findings, the files and the verdict of that kind.
    /// </summary>
    /// <param name="outcome">The kind of outcome the review has.</param>
    [Theory]
    [InlineData("refused")]
    [InlineData("warnings only")]
    [InlineData("clean")]
    [InlineData("incomplete")]
    public async Task PushResultShowsWhatWasReviewed(string outcome)
    {
        using(var host = new ReviewHost())
        {
            var findings = new List<Finding>();
            var coverage = new List<Coverage> { Samples.Reviewed("src/a.cs"), Samples.Reviewed("src/b.cs"), Samples.Reviewed("src/c.cs") };
            var reviewOutcome = ReviewOutcome.Clean;

            if(outcome == "refused" || outcome == "warnings only")
            {
                findings.Add(Samples.Finding(new FindingSample
                {
                    File = "src/a.cs",
                    Line = 9,
                    RuleId = "TEAM002",
                    Severity = Severity.Warn
                }));
                findings.Add(Samples.Finding(new FindingSample
                {
                    File = "src/a.cs",
                    Line = 3,
                    RuleId = "TEAM001",
                    Severity = outcome == "refused" ? Severity.Block : Severity.Warn
                }));
                findings.Add(Samples.Finding(new FindingSample
                {
                    File = "src/b.cs",
                    Line = 4,
                    RuleId = "TEAM002",
                    Severity = Severity.Warn
                }));
                reviewOutcome = outcome == "refused" ? ReviewOutcome.Blocked : ReviewOutcome.Warned;
            }
            else if(outcome == "incomplete")
            {
                coverage[2] = Samples.NotReviewed("src/c.cs", "the file does not parse");
                reviewOutcome = ReviewOutcome.Incomplete;
            }

            var result = Samples.Result(new ResultSample
            {
                Outcome = reviewOutcome,
                Findings = findings,
                Coverage = coverage
            });

            host.Review.Result = new FixedReviewResult(result).Answer;

            await host.RunAsync();

            var model = host.Model;

            Assert.True(model.HasResult);
            Assert.Equal(2, model.Verdict.Facts.Count);
            Assert.True(model.Verdict.Facts[0].IsFiles);
            Assert.Equal("3 files", model.Verdict.Facts[0].Text);
            Assert.True(model.Verdict.Facts[1].IsTime);
            var shown = ShownFindings(model.FileGroups);

            if(outcome == "refused" || outcome == "warnings only")
            {
                Assert.Equal(outcome == "refused" ? VerdictKind.Refused : VerdictKind.AllowedWithWarnings, model.Verdict.Kind);
                Assert.Equal(outcome == "refused" ? 1 : 0, model.BlockingCount);
                Assert.Equal(new string[] { $"src/a.cs:3 TEAM001 {(outcome == "refused" ? "block" : "warn")}", "src/a.cs:9 TEAM002 warn", "src/b.cs:4 TEAM002 warn" }, shown.Order(StringComparer.Ordinal));
                var expectedPaths = new string[] { "src/a.cs", "src/b.cs" };

                Assert.Equal(expectedPaths, ShownPaths.OfGroups(model.FileGroups));
                var panelFiles = model.Panel.Files;

                Assert.True(PanelFiles.SingleWithPath(panelFiles, "src/a.cs").HasFindings);
                Assert.True(PanelFiles.SingleWithPath(panelFiles, "src/c.cs").IsClean);
                Assert.False(model.HasCleanPush);
            }
            else if(outcome == "clean")
            {
                Assert.Equal(VerdictKind.AllowedClean, model.Verdict.Kind);
                Assert.Empty(shown);
                var expectedCleanPaths = new string[] { "src/a.cs", "src/b.cs", "src/c.cs" };

                Assert.Equal(ShownPaths.OfPanel(model.Panel.Files), expectedCleanPaths, StringComparer.Ordinal);

                foreach(var file in model.Panel.Files)
                {
                    Assert.True(file.IsClean);
                }

                Assert.True(model.HasCleanPush);
                Assert.Equal("3 in this push, none with findings", model.Panel.Head);
            }
            else
            {
                // zero findings, and still not a pass: the file that could not be read is named with its reason
                Assert.Equal(VerdictKind.Incomplete, model.Verdict.Kind);
                Assert.Empty(shown);
                Assert.False(model.HasCleanPush);
                var notReviewed = PanelFiles.SingleNotReviewed(model.Panel.Files);

                Assert.Equal("src/c.cs", notReviewed.Path);
                Assert.Contains("does not parse", notReviewed.NotReviewedReason, StringComparison.Ordinal);
                Assert.True(model.Reasons.HasAny);
                Assert.True(model.Run.IsMain);
            }
        }
    }

    /// <summary>
    /// While a review runs the run button accepts no second run and the choice of another scope starts nothing, so the review runs once.
    /// </summary>
    [AvaloniaFact]
    public async Task RunningReviewAcceptsOnlyOneRun()
    {
        using(var host = new ReviewHost())
        {
            host.Review.Gate = new ManualResetEventSlim();
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = "a.cs",
                    Line = 3,
                    RuleId = "TEAM001",
                    Severity = Severity.Block
                }) },
                Coverage = new Coverage[] { Samples.Reviewed("a.cs") }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            var model = host.Model;

            var first = model.RunCommand.ExecuteAsync(null);

            await Task.Run(new ReviewEntryWait(host.Review).Run, TestContext.Current.CancellationToken);
            var second = model.RunCommand.ExecuteAsync(null);

            model.SelectedChoice = model.Choices[2];
            model.SelectedChoice = model.Choices[0];

            Assert.True(model.IsBusy);
            Assert.False(model.RunCommand.CanExecute(null));
            Assert.Single(host.Review.Scopes);

            host.Review.Gate.Set();
            await first;
            await second;

            Assert.Single(host.Review.Scopes);
            Assert.False(model.IsBusy);
            Assert.True(model.RunCommand.CanExecute(null));
            Assert.Equal(VerdictKind.Refused, model.Verdict.Kind);
            Assert.True(model.HasResult);
        }
    }

    /// <summary>
    /// A review that cannot run (no push, no repository, bad settings, a target outside the folder) says what happened and leaves
    /// the earlier result as it was.
    /// </summary>
    /// <param name="situation">What stops the review from running.</param>
    [Theory]
    [InlineData("no push")]
    [InlineData("no repository")]
    [InlineData("bad settings")]
    [InlineData("target outside the folder")]
    public async Task UnavailableReviewExplainsWhatHappened(string situation)
    {
        using(var host = new ReviewHost(insideRepository: situation != "no repository"))
        {
            var model = host.Model;

            if(situation == "no push")
            {
                var noPush = PushScopeAnswer.None("This repository has no remote, so the branch main has nowhere to be pushed.", "main");

                host.Review.PushScope = new FixedPushScope(noPush).Answer;
                await host.RunAsync();

                Assert.Equal(VerdictKind.NoPush, model.Verdict.Kind);
                Assert.Contains("no remote", model.Verdict.Lead, StringComparison.Ordinal);
                Assert.False(model.HasResult);
                Assert.Empty(host.Review.Scopes);
            }
            else if(situation == "no repository")
            {
                Assert.Equal(VerdictKind.NoRepository, model.Verdict.Kind);
                Assert.False(model.CanRun);
                Assert.False(model.RunCommand.CanExecute(null));
            }
            else if(situation == "bad settings")
            {
                host.Review.Failure = new SettingsException("The rules cannot be read.", 3, 7);
                await host.RunAsync();
                Assert.NotNull(model.BannerText);
                Assert.Contains("(3,7)", model.BannerText, StringComparison.Ordinal);
                Assert.Contains("cannot be read", model.BannerText, StringComparison.Ordinal);
                Assert.False(model.HasResult);
                Assert.Equal(VerdictKind.NoReview, model.Verdict.Kind);
            }
            else
            {
                var result = Samples.Result(new ResultSample
                {
                    Outcome = ReviewOutcome.Warned,
                    Findings = new Finding[] { Samples.Finding(new FindingSample
                    {
                        File = "a.cs",
                        Line = 3,
                        RuleId = "TEAM002",
                        Severity = Severity.Warn
                    }) },
                    Coverage = new Coverage[] { Samples.Reviewed("a.cs") }
                });

                host.Review.Result = new FixedReviewResult(result).Answer;
                model.SelectedChoice = model.Choices[2];
                await host.RunAsync();
                var before = model.Verdict;

                host.Review.Failure = new ReviewTargetException("The folder is outside the repository.");
                model.UseTarget(Path.Combine(Path.GetTempPath(), "elsewhere"));
                await host.RunAsync();
                Assert.Contains("outside the repository", model.BannerText, StringComparison.Ordinal);
                Assert.Same(before, model.Verdict);
                Assert.True(model.HasResult);
                Assert.Single(model.FileGroups);
            }
        }
    }

    /// <summary>
    /// A push with nothing to push after a run with findings retires the earlier result, its findings and the copy of all of them.
    /// </summary>
    [Fact]
    public async Task NoPushAfterARunWithFindingsRetiresTheEarlierResult()
    {
        using(var host = new ReviewHost())
        {
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = "a.cs",
                    Line = 3,
                    RuleId = "TEAM001",
                    Severity = Severity.Block
                }) },
                Coverage = new Coverage[] { Samples.Reviewed("a.cs") }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            await host.RunAsync();

            Assert.True(host.Model.HasResult);
            Assert.True(host.Model.CanCopyAll);

            var noPush = PushScopeAnswer.None("This repository has no remote, so the branch main has nowhere to be pushed.", "main");

            host.Review.PushScope = new FixedPushScope(noPush).Answer;
            await host.RunAsync();

            var model = host.Model;

            Assert.Equal(VerdictKind.NoPush, model.Verdict.Kind);
            Assert.False(model.HasResult);
            Assert.False(model.CanCopyAll);
            Assert.False(model.HasBlocking);
            Assert.Empty(model.FileGroups);
            Assert.False(ListsAFileGroupOrAFinding(model.Items));
        }
    }

    /// <summary>
    /// A folder review of the repository, a subfolder or a project file reviews that target as a whole folder and names it in the
    /// verdict.
    /// </summary>
    /// <param name="target">The kind of target that is picked.</param>
    /// <param name="relative">The path of the target inside the repository.</param>
    /// <param name="clean">Whether the review finds nothing.</param>
    [Theory]
    [InlineData("repository", "", false)]
    [InlineData("subfolder", "src/Billing", false)]
    [InlineData("project", "src/Billing/Billing.csproj", true)]
    public async Task FolderRunUsesTheSelectedTarget(string target, string relative, bool clean)
    {
        using(var host = new ReviewHost())
        {
            var path = relative.Length == 0 ? string.Empty : Path.Combine(host.RepositoryPath, relative.Replace('/', Path.DirectorySeparatorChar));
            var findings = clean ? new List<Finding>() : new List<Finding>
            {
                Samples.Finding(new FindingSample
                {
                    File = "src/Billing/a.cs",
                    Line = 3,
                    RuleId = "TEAM001",
                    Severity = Severity.Block
                }),
                Samples.Finding(new FindingSample
                {
                    File = "src/Billing/a.cs",
                    Line = 8,
                    RuleId = "TEAM002",
                    Severity = Severity.Warn
                })
            };
            var result = new ReviewResult
            {
                Outcome = clean ? ReviewOutcome.Clean : ReviewOutcome.Blocked,
                Findings = findings,
                Coverage = new Coverage[] { Samples.Reviewed("src/Billing/a.cs") },
                Skipped = new List<string>(),
                Summary = string.Empty,
                Duration = TimeSpan.FromSeconds(1)
            };

            host.Review.Result = new FixedReviewResult(result).Answer;
            var model = host.Model;

            model.SelectedChoice = model.Choices[2];
            model.UseTarget(path);

            Assert.Empty(host.Review.Scopes);

            await host.RunAsync();

            var scope = Assert.Single(host.Review.Scopes);

            Assert.Equal(ScopeKind.WholeFolder, scope.Kind);
            Assert.Equal(path, scope.TargetPath);
            var expectedLabel = relative.Length == 0 ? "invoicing" : relative;

            Assert.Equal($"in {expectedLabel}", model.Verdict.HeadingTail);
            Assert.False(model.Verdict.LeavesOutUncommitted);
            if(clean)
            {
                Assert.Equal(VerdictKind.FolderClean, model.Verdict.Kind);
                Assert.Empty(model.FileGroups);
            }
            else
            {
                Assert.Equal(VerdictKind.FolderFindings, model.Verdict.Kind);
                var shown = Assert.Single(model.FileGroups).Findings;

                var expectedEffects = new string[] { "Would block", "Would warn" };

                Assert.Equal(expectedEffects, EffectWordsOf(shown));
            }

            Assert.Equal(target == "repository" ? string.Empty : path, model.FolderPath);
        }
    }

    /// <summary>
    /// Switching between the push and a folder shows the last review of each scope again, with the rule chosen in it, and the run
    /// button says "Review again" only where there is a review to repeat.
    /// </summary>
    [Fact]
    public async Task SwitchingScopePreservesEachLastReview()
    {
        using(var host = new ReviewHost())
        {
            var folderResult = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Warned,
                Findings = new Finding[]
                {
                    Samples.Finding(new FindingSample
                    {
                        File = "a.cs",
                        Line = 3,
                        RuleId = "TEAM001",
                        Severity = Severity.Warn
                    }),
                    Samples.Finding(new FindingSample
                    {
                        File = "b.cs",
                        Line = 4,
                        RuleId = "TEAM002",
                        Severity = Severity.Warn
                    })
                },
                Coverage = new Coverage[] { Samples.Reviewed("a.cs"), Samples.Reviewed("b.cs") }
            });
            var pushResult = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Clean,
                Coverage = new Coverage[] { Samples.Reviewed("c.cs") }
            });

            host.Review.Result = new ReviewResultByScopeKind(folderResult, pushResult).Answer;
            var model = host.Model;

            await host.RunAsync();

            Assert.Equal(VerdictKind.AllowedClean, model.Verdict.Kind);

            model.SelectedChoice = model.Choices[2];
            var target = Path.Combine(host.RepositoryPath, "src");

            model.UseTarget(target);
            Assert.False(model.HasResult);
            Assert.Single(host.Review.Scopes);

            await host.RunAsync();
            model.RuleCount.Rows[1].ChooseCommand.Execute(null);
            Assert.Equal(2, host.Review.Scopes.Count);

            model.SelectedChoice = model.Choices[0];
            Assert.Equal(VerdictKind.AllowedClean, model.Verdict.Kind);
            Assert.Equal("c.cs", Assert.Single(model.Panel.Files).Path);
            model.SelectedChoice = model.Choices[2];

            Assert.Equal(VerdictKind.FolderFindings, model.Verdict.Kind);
            Assert.Equal("TEAM002", model.RuleCount.ChosenRule);
            Assert.Equal(target, model.FolderPath);
            Assert.Equal("b.cs", Assert.Single(model.FileGroups).Path);
            Assert.Equal(2, host.Review.Scopes.Count);

            Assert.Equal("Review again", model.Run.Text);
            Assert.Equal(model.Run.Text, model.Run.Name);
            var changes = new ChangedPropertyNames();

            model.Run.PropertyChanged += changes.OnChanged;
            model.UseTarget(Path.Combine(host.RepositoryPath, "other"));
            Assert.Equal("Review now", model.Run.Text);
            Assert.Equal(model.Run.Text, model.Run.Name);
            Assert.Contains(nameof(model.Run.Text), changes.Names);
            Assert.Contains(nameof(model.Run.Name), changes.Names);
        }
    }

    /// <summary>
    /// A folder reviewed again while a rule is chosen, whose run ends after the choice moved to the push: the count by rule on the
    /// page does not change meanwhile. Coming back shows the rules of the new result with none chosen, and choosing one filters the
    /// new files.
    /// </summary>
    [Fact]
    public async Task AFolderRerunThatEndsOnAnotherPageLeavesTheShownRulesAlone()
    {
        using(var host = new ReviewHost())
        {
            using(var gate = new ManualResetEventSlim())
            {
                var model = host.Model;
                var changes = new ChangedPropertyNames();

                host.Review.Result = new FixedReviewResult(WarnedResult("a.cs", "b.cs", "TEAM002")).Answer;
                model.SelectedChoice = model.Choices[2];
                await host.RunAsync();
                model.RuleCount.Rows[1].ChooseCommand.Execute(null);
                Assert.Equal("TEAM002", model.RuleCount.ChosenRule);

                host.Review.Result = new FixedReviewResult(WarnedResult("c.cs", "d.cs", "TEAM003")).Answer;
                host.Review.Entered.Reset();
                host.Review.Gate = gate;
                var run = host.RunAsync();

                try
                {
                    Assert.True(host.Review.Entered.Wait(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken));
                    model.SelectedChoice = model.Choices[0];
                    model.RuleCount.PropertyChanged += changes.OnChanged;
                }
                finally
                {
                    gate.Set();
                    await run;
                }

                Assert.DoesNotContain(nameof(model.RuleCount.Rows), changes.Names);
                Assert.DoesNotContain(nameof(model.RuleCount.Head), changes.Names);
                Assert.DoesNotContain(nameof(model.RuleCount.ChosenRule), changes.Names);
                Assert.False(model.HasResult);

                model.SelectedChoice = model.Choices[2];

                Assert.Equal(2, model.RuleCount.Rows.Count);
                Assert.Equal("TEAM001", model.RuleCount.Rows[0].RuleId);
                Assert.Equal("TEAM003", model.RuleCount.Rows[1].RuleId);
                Assert.Null(model.RuleCount.ChosenRule);
                Assert.False(model.RuleCount.Rows[1].IsSteppedBack);
                Assert.Equal(2, model.FileGroups.Count);

                model.RuleCount.Rows[1].ChooseCommand.Execute(null);

                Assert.True(model.RuleCount.Rows[1].IsChosen);
                Assert.Equal("d.cs", Assert.Single(model.FileGroups).Path);
            }
        }
    }

    /// <summary>
    /// A folder reviewed again, where a rule is chosen or cleared while the run is under way and the run then fails: the banner says
    /// why, and the verdict counts the findings of the files listed and names the rule chosen by then.
    /// </summary>
    /// <param name="clears">Whether the rule chosen before the run is cleared; otherwise one is chosen while none was.</param>
    /// <param name="badSettings">Whether the settings cannot be read; otherwise the run ends in an error nobody expected.</param>
    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task AFailedFolderRerunKeepsTheVerdictOfTheRuleChosenMeanwhile(bool clears, bool badSettings)
    {
        using(var host = new ReviewHost())
        {
            using(var gate = new ManualResetEventSlim())
            {
                var model = host.Model;

                host.Review.Result = new FixedReviewResult(WarnedResult("a.cs", "b.cs", "TEAM002")).Answer;
                model.SelectedChoice = model.Choices[2];
                await host.RunAsync();
                if(clears)
                    model.RuleCount.Rows[1].ChooseCommand.Execute(null);

                host.Review.Failure = badSettings ? new SettingsException("The rules cannot be read.", 3, 7) : new InvalidOperationException("The disk went away.");
                host.Review.Entered.Reset();
                host.Review.Gate = gate;
                var run = host.RunAsync();

                try
                {
                    Assert.True(host.Review.Entered.Wait(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken));
                    if(clears)
                    {
                        model.RuleCount.ClearCommand.Execute(null);
                    }
                    else
                    {
                        model.RuleCount.Rows[1].ChooseCommand.Execute(null);
                    }

                    Assert.True(model.IsBusy);
                }
                finally
                {
                    gate.Set();
                    await run;
                }

                var expectedPaths = clears ? new string[] { "a.cs", "b.cs" } : new string[] { "b.cs" };
                var expectedCounts = clears ? new string[] { "2 would only warn" } : new string[] { "1 would only warn", "TEAM002" };

                Assert.False(model.IsBusy);
                Assert.Contains(badSettings ? "cannot be read" : "failed unexpectedly", model.BannerText, StringComparison.Ordinal);
                Assert.Equal(badSettings, model.BannerOffersSettingsFile);
                Assert.Equal(clears ? null : "TEAM002", model.RuleCount.ChosenRule);
                Assert.Equal(expectedPaths, ShownPaths.OfGroups(model.FileGroups));
                Assert.Equal(VerdictKind.FolderFindings, model.Verdict.Kind);
                Assert.Equal(clears ? "2 findings" : "1 finding", model.Verdict.Heading);
                Assert.Equal(expectedCounts, CountTextsOf(model.Verdict));
            }
        }
    }

    private static List<string> CountTextsOf(VerdictViewModel verdict)
    {
        var texts = new List<string>();

        foreach(var piece in verdict.Counts)
        {
            texts.Add(piece.Text);
        }

        return texts;
    }

    /// <summary>
    /// A result with one warning of TEAM001 in the first file and one of another rule in the second.
    /// </summary>
    private static ReviewResult WarnedResult(string first, string second, string secondRule)
    {
        return Samples.Result(new ResultSample
        {
            Outcome = ReviewOutcome.Warned,
            Findings = new Finding[]
            {
                Samples.Finding(new FindingSample
                {
                    File = first,
                    Line = 3,
                    RuleId = "TEAM001",
                    Severity = Severity.Warn
                }),
                Samples.Finding(new FindingSample
                {
                    File = second,
                    Line = 4,
                    RuleId = secondRule,
                    Severity = Severity.Warn
                })
            },
            Coverage = new Coverage[] { Samples.Reviewed(first), Samples.Reviewed(second) }
        });
    }

    private static List<string> EffectWordsOf(IReadOnlyList<FindingViewModel> findings)
    {
        var words = new List<string>();

        foreach(var finding in findings)
        {
            words.Add(finding.EffectWord);
        }

        return words;
    }

    private static List<string> ShownFindings(IReadOnlyList<FileGroupViewModel> groups)
    {
        var shown = new List<string>();

        foreach(var group in groups)
        {
            foreach(var finding in group.Findings)
            {
                var effect = finding.IsBlock ? "block" : "warn";

                shown.Add($"{group.Path}:{finding.Line} {finding.RuleId} {effect}");
            }
        }

        return shown;
    }

    private static bool ListsAFileGroupOrAFinding(IEnumerable<object> items)
    {
        foreach(var item in items)
        {
            if(item is FileGroupViewModel || item is FindingViewModel)
                return true;
        }

        return false;
    }

    private static ScopeFacts FactsOf(ReviewScope scope)
    {
        var refs = new List<string>();

        foreach(var pushed in scope.PushedRefs.Refs)
        {
            refs.Add($"{pushed.LocalRef} {pushed.LocalObject} {pushed.RemoteRef} {pushed.RemoteObject}");
        }

        return new ScopeFacts(scope.Kind, scope.RemoteName, scope.RemoteUrl, string.Join(" | ", refs));
    }

    private static CommandResult Run(IReviewService review, string input, params string[] arguments)
    {
        var output = new StringWriter();
        var workFolder = Path.Combine(Path.GetTempPath(), "cf-app-tests-work");
        var programFolder = Path.Combine(Path.GetTempPath(), "cf-app-tests-program");
        var environment = new CommandEnvironment
        {
            CurrentFolder = workFolder,
            ProgramFolder = programFolder,
            ProgramPath = Path.Combine(programFolder, "commitfence"),
            Input = new StringReader(input),
            Output = output,
            Error = new StringWriter(),
            ShowTrace = false
        };
        var exitCode = new CommandRunner(new CommitFenceServices { ProductInfo = new ProductInfoService(), Review = review }, environment).Run(arguments);

        return new CommandResult(exitCode, output.ToString());
    }
}