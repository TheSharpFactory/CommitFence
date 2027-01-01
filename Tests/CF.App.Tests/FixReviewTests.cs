using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using CF.App.Review;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using CF.Cli.Commands;
using CF.Composition;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Services;
using Xunit;

namespace CF.Integration.Tests;

/// <summary>
/// A fix applied from the command line and from the Review screen: each writes the fixed bytes to the file it asked the fix for, the
/// findings it covers are marked, and the counts follow the rule filter.
/// </summary>
public sealed class FixReviewTests
{
    /// <summary>
    /// The fix command and then the Review screen each ask for the fix of the reviewed file and write its fixed bytes to that file on
    /// disk. On the screen the keyboard alone applies it, and the focus moves to the next finding.
    /// </summary>
    [AvaloniaFact]
    public async Task CommandAndReviewEachWriteTheFixToTheReviewedFileAndFocusMovesToTheNextFinding()
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path);

            using(var shell = new ShellHost(new ShellHostParts
            {
                FileRules = FixReviewFixture.FileRules,
                Fixes = fixture,
                ParentFolder = scratch.Path
            }))
            {
                var refs = PushedRefs.FromRefs(new PushedRef[]
                {
                    new PushedRef("refs/heads/main", "123", "refs/heads/main", "100"),
                    new PushedRef("refs/heads/other", "456", "refs/heads/other", "100")
                });
                var pushScope = PushScopeAnswer.Found(ReviewScope.ForPush("origin", "origin", refs), "main", "origin");

                shell.Review.PushScope = new FixedPushScope(pushScope).Answer;
                shell.Review.Result = new FixtureReviewResultByRefs(fixture).Answer;
                File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);
                using(var output = new StringWriter())
                {
                    using(var error = new StringWriter())
                    {
                        var folder = shell.RepositoryPath;
                        var environment = new CommandEnvironment
                        {
                            CurrentFolder = folder,
                            ProgramFolder = folder,
                            ProgramPath = Path.Combine(folder, "commitfence"),
                            Input = TextReader.Null,
                            Output = output,
                            Error = error,
                            ShowTrace = false
                        };
                        var services = shell.Services;
                        var runner = new CommandRunner(new CommitFenceServices
                        {
                            ProductInfo = services.ProductInfo,
                            Rules = services.Rules,
                            Review = services.Review,
                            Setup = services.Setup,
                            Updater = services.Updater,
                            Folders = new FixedFolderService(new OpenedFolder
                            {
                                FolderPath = fixture.Repository.WorkFolder,
                                SettingsPath = Path.Combine(fixture.Repository.WorkFolder, "commitfence.json"),
                                Name = "invoicing",
                                InsideRepository = true,
                                Repository = fixture.Repository
                            }),
                            Fixes = services.Fixes
                        }, environment);

                        Assert.Equal(ExitCode.BadSettingsOrUsage, runner.Run(new string[] { "fix", "IDE0011", FixReviewFixture.Source, "--head", "other" }));
                        Assert.Contains("'--head' is not understood here.", error.ToString(), StringComparison.Ordinal);
                        Assert.Equal(0, fixture.Previews);

                        Assert.Equal(ExitCode.Passed, runner.Run(new string[] { "fix", "IDE0011", FixReviewFixture.Source, "--apply" }));
                        Assert.Equal(1, fixture.Previews);
                        Assert.Empty(shell.Review.Scopes);
                        shell.Review.Result = new FixtureReviewResult(fixture, false).Answer;
                        Assert.Contains("Applied the fix to InvoiceTotals.cs." + Environment.NewLine + "Line 6 and line 8: an if with a body on its line now has braces.", output.ToString(), StringComparison.Ordinal);

                        Assert.Equal(FixReviewFixture.After, File.ReadAllBytes(fixture.PathToSource));

                        File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);

                        using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 1040 }))
                        {
                            shell.Model.ShowReview();
                            await shell.Model.Review.RunCommand.ExecuteAsync(null);

                            var group = Assert.Single(shell.Model.Review.FileGroups);
                            var findings = group.Findings;
                            var first = findings[0];

                            await first.Preparation;
                            host.Pump();

                            Assert.True(first.HasChanges);
                            Assert.Equal("Line 6 and line 8: an if with a body on its line now has braces.", first.ChangesText);
                            Assert.Equal("The fix changes 2 places (+8 −2), every IDE0011 in this file, also lines this push did not change.", first.ReachText);

                            var labels = PlaceLabelsOf(first.Difference);

                            Assert.Equal(2, labels.Count);
                            Assert.Equal(6, labels[0].OldLine);
                            Assert.Equal("This finding", labels[0].PlaceLabel);
                            Assert.Equal(8, labels[1].OldLine);
                            Assert.Equal("Also line 8, Warns", labels[1].PlaceLabel);

                            var header = host.Find<Button>(new FindingHeaderButton(first).Matches);

                            Assert.NotNull(header);
                            Assert.True(header.Focus());
                            host.Press(PhysicalKey.Tab);

                            var open = Assert.IsType<Button>(FocusedElement.In(host));

                            Assert.StartsWith("Open ", AutomationProperties.GetName(open), StringComparison.Ordinal);
                            host.Press(PhysicalKey.Tab);

                            var difference = Assert.IsType<DiffCode>(FocusedElement.In(host));

                            host.Press(PhysicalKey.A, RawInputModifiers.Control);
                            Assert.Contains("return maximum;", difference.SelectedText, StringComparison.Ordinal);
                            host.Press(PhysicalKey.Tab);

                            var apply = Assert.IsType<Button>(FocusedElement.In(host));

                            Assert.Equal("Apply fix", AutomationProperties.GetName(apply));

                            var reviewsBeforeApply = shell.Review.Scopes.Count;

                            host.Press(PhysicalKey.Enter);
                            await first.ApplyFixCommand.ExecutionTask;
                            host.Pump();

                            Assert.Equal(reviewsBeforeApply, shell.Review.Scopes.Count);
                            Assert.True(first.IsFixed);
                            Assert.False(first.IsOpen);
                            Assert.Equal(FixReviewFixture.After, File.ReadAllBytes(fixture.PathToSource));
                            Assert.True(findings[1].IsFixed);
                            Assert.False(findings[1].IsOpen);
                            Assert.Same(findings[2], Assert.IsType<Button>(FocusedElement.In(host)).DataContext);

                            findings[2].IsOpen = true;
                            Assert.True(findings[2].FileChanged);
                            Assert.False(findings[2].OffersFix);
                            Assert.Null(findings[2].Preparation);
                            Assert.Null(findings[2].ApplyFailure);
                            Assert.True(findings[2].IsExcerptStale);
                            Assert.True(findings[2].HasFixNotice);
                            Assert.False(findings[2].ShowsNoFix);
                            Assert.Equal("A fix changed this file after the review. Review again to prepare a fix for this finding.", findings[2].FixNoticeText);
                            Assert.Equal("1 fix applied to your files, covering 2 findings. It is not committed yet: review again to update this verdict.", shell.Model.Review.AppliedFixes.Text);
                            Assert.Equal(0, group.BlockCount);
                            Assert.Equal(2, group.WarnCount);
                            Assert.Equal(1, shell.Model.Review.BlockingCount);
                            Assert.Equal("2 fixed", group.FixedText);

                            var panelFile = Assert.Single(shell.Model.Review.Panel.Files);

                            Assert.Same(group, panelFile.Group);
                            Assert.Contains("0 blocking, 2 warning, 2 fixed", panelFile.SpokenName, StringComparison.Ordinal);
                            Assert.Equal(2, fixture.Previews);
                            Assert.Equal(FixReviewFixture.After, File.ReadAllBytes(fixture.PathToSource));
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Applying a fix marks every finding of its rule in the file, whatever tree a review reported it in, and the counts of a file
    /// follow the rule that is chosen.
    /// </summary>
    [AvaloniaFact]
    public async Task ApplyMarksTheFindingsOfItsRuleAndFileCountsFollowTheRuleFilter()
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path);

            using(var shell = new ShellHost(new ShellHostParts
            {
                FileRules = FixReviewFixture.FileRules,
                Fixes = fixture,
                ParentFolder = scratch.Path
            }))
            {
                shell.Review.Result = new FixtureReviewResult(fixture, true).Answer;
                File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);

                var review = shell.Model.Review;

                review.SelectedChoice = review.Choices[2];
                await review.RunCommand.ExecuteAsync(null);
                RuleRows.SingleOf(review.RuleCount, "IDE0011").ChooseCommand.Execute(null);

                var group = Assert.Single(review.FileGroups);
                var fixable = SingleFindingAtLine(group, 8);

                fixable.IsOpen = true;
                await fixable.Preparation;
                await fixable.ApplyFixCommand.ExecuteAsync(null);

                Assert.Equal(3, FixedFindingsOf(group).Count);

                foreach(var finding in group.Findings)
                {
                    if(finding.RuleId != "IDE0011")
                        Assert.True(finding.FileChanged);
                }

                Assert.Equal("0 blocking, 0 warning, 3 fixed", group.SpokenCounts);
                Assert.Contains("covering 3 findings", review.AppliedFixes.Text, StringComparison.Ordinal);

                RuleRows.SingleOf(review.RuleCount, "IDE0055").ChooseCommand.Execute(null);
                group = Assert.Single(review.FileGroups);
                Assert.True(Assert.Single(group.Findings).FileChanged);
                Assert.Equal(0, group.FixedCount);
                Assert.Equal("0 blocking, 1 warning", group.SpokenCounts);

                review.RuleCount.ClearCommand.Execute(null);
                Assert.Equal("0 blocking, 2 warning, 3 fixed", Assert.Single(review.FileGroups).SpokenCounts);
            }
        }
    }

    /// <summary>
    /// After a fix that leaves a place as it was, the finding at that place stays open, and the preview counts the places it fixes
    /// out of the places of the rule in the file.
    /// </summary>
    [AvaloniaFact]
    public async Task AFindingAtAPlaceTheFixLeftStaysOpen()
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path) { LeavesTheSecondPlace = true };

            using(var shell = new ShellHost(new ShellHostParts
            {
                FileRules = FixReviewFixture.FileRules,
                Fixes = fixture,
                ParentFolder = scratch.Path
            }))
            {
                shell.Review.Result = new FixtureReviewResult(fixture, false).Answer;
                File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);

                var review = shell.Model.Review;

                review.SelectedChoice = review.Choices[2];
                await review.RunCommand.ExecuteAsync(null);
                RuleRows.SingleOf(review.RuleCount, "IDE0011").ChooseCommand.Execute(null);

                var group = Assert.Single(review.FileGroups);
                var fixable = SingleFindingAtLine(group, 6);
                var left = SingleFindingAtLine(group, 8);

                left.IsOpen = true;
                await left.Preparation;

                Assert.False(left.OffersFix);
                Assert.False(left.ShowsFixButton);
                Assert.True(left.HasCode);
                Assert.True(left.HasPreparationProblem);
                Assert.Equal("No automatic fix: the else of this if belongs to another one", left.PreparationProblem);

                fixable.IsOpen = true;
                await fixable.Preparation;

                Assert.Equal("The fix changes 1 of 2 places of IDE0011 in this file (+4 −1).", fixable.ReachText);

                await fixable.ApplyFixCommand.ExecuteAsync(null);

                Assert.Same(fixable, Assert.Single(FixedFindingsOf(group)));
                Assert.False(left.IsFixed);
                Assert.Equal(FixReviewFixture.AfterFirstPlaceOnly, File.ReadAllBytes(fixture.PathToSource));
            }
        }
    }

    /// <summary>
    /// A file that changed after the fix was prepared is not written, and the finding says that, in the words the command line gives.
    /// </summary>
    [AvaloniaFact]
    public async Task AFileChangedAfterTheFixWasPreparedIsNotWrittenAndTheFindingSaysSo()
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path);

            using(var shell = new ShellHost(new ShellHostParts
            {
                FileRules = FixReviewFixture.FileRules,
                Fixes = fixture,
                ParentFolder = scratch.Path
            }))
            {
                shell.Review.Result = new FixtureReviewResult(fixture, false).Answer;
                File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);

                var review = shell.Model.Review;

                review.SelectedChoice = review.Choices[2];
                await review.RunCommand.ExecuteAsync(null);
                RuleRows.SingleOf(review.RuleCount, "IDE0011").ChooseCommand.Execute(null);

                var finding = SingleFindingAtLine(Assert.Single(review.FileGroups), 6);

                finding.IsOpen = true;
                await finding.Preparation;
                File.AppendAllText(fixture.PathToSource, "// changed outside the app");
                await finding.ApplyFixCommand.ExecuteAsync(null);

                var changed = File.ReadAllBytes(fixture.PathToSource);

                Assert.False(finding.IsFixed);
                Assert.True(finding.HasFixNotice);
                Assert.Equal("Nothing was written to your file: it changed after the fix was prepared.", finding.FixNoticeText);
                Assert.Equal(changed, File.ReadAllBytes(fixture.PathToSource));
                Assert.DoesNotContain("after the review", finding.FixNoticeText, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// In a review of the staged changes, when lines the review did not read are written to the file above a place the fix leaves as it
    /// was: a fix prepared before is not written, the finding at that place and another finding of its rule offer no fix, and no
    /// finding is marked fixed.
    /// </summary>
    [AvaloniaFact]
    public async Task NoFindingIsMarkedFixedWhenTheFileOnDiskIsNotTheReviewedCopy()
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path) { ReadsTheFileOnDisk = true };

            using(var shell = new ShellHost(new ShellHostParts
            {
                FileRules = FixReviewFixture.FileRules,
                Fixes = fixture,
                ParentFolder = scratch.Path
            }))
            {
                shell.Review.Result = new FixtureReviewResult(fixture, false).Answer;
                File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);

                var review = shell.Model.Review;

                review.SelectedChoice = review.Choices[1];
                await review.RunCommand.ExecuteAsync(null);

                var group = Assert.Single(review.FileGroups);
                var prepared = SingleFindingAtLine(group, 6);

                prepared.IsOpen = true;
                await prepared.Preparation;
                Assert.True(prepared.OffersFix);

                File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.WithLinesAboveTheSecondPlace);
                await prepared.ApplyFixCommand.ExecuteAsync(null);

                Assert.Empty(FixedFindingsOf(group));
                Assert.Equal("Nothing was written to your file: it changed after the fix was prepared.", prepared.FixNoticeText);

                await ApplyInANewReviewAsync(review, fixture, 8);
                await ApplyInANewReviewAsync(review, fixture, 6);
            }
        }
    }

    /// <summary>
    /// Reviews again with the lines written above the second place, applies the fix from the finding at the line given, and finds no
    /// finding marked fixed and the notice of a file that is not the reviewed copy.
    /// </summary>
    private static async Task ApplyInANewReviewAsync(ReviewViewModel review, FixReviewFixture fixture, int line)
    {
        File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.WithLinesAboveTheSecondPlace);
        await review.RunCommand.ExecuteAsync(null);

        var group = Assert.Single(review.FileGroups);
        var blocking = review.BlockingCount;
        var finding = SingleFindingAtLine(group, line);

        finding.IsOpen = true;
        await finding.Preparation;
        await finding.ApplyFixCommand.ExecuteAsync(null);

        Assert.Empty(FixedFindingsOf(group));
        Assert.Equal(blocking, review.BlockingCount);
        Assert.Equal(FixReviewFixture.WithLinesAboveTheSecondPlace, File.ReadAllBytes(fixture.PathToSource));
        Assert.False(finding.OffersFix);
        Assert.True(finding.IsExcerptStale);
        Assert.Equal("Your copy on disk is not the staged copy this review read. Stage it and review again to prepare a fix for this finding.", finding.FixNoticeText);
    }

    /// <summary>
    /// Both findings of a code rule that has a fix offer it. A finding of a rule of .editorconfig offers none, and neither does a finding
    /// of a code rule whose definition the review names but that has no fix.
    /// </summary>
    [AvaloniaFact]
    public async Task OnlyAFindingOfARuleThatCanBeFixedOffersTheFix()
    {
        using(var scratch = new TestFolder())
        {
            var fixture = new FixReviewFixture(scratch.Path);

            using(var shell = new ShellHost(new ShellHostParts
            {
                FileRules = FixReviewFixture.FileRules,
                Fixes = fixture,
                ParentFolder = scratch.Path
            }))
            {
                shell.Review.Result = new FixtureReviewResult(fixture, false).Answer;
                File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);

                await shell.Model.Review.RunCommand.ExecuteAsync(null);

                var findings = Assert.Single(shell.Model.Review.FileGroups).Findings;

                Assert.Equal(new string[] { "IDE0011", "IDE0011", "IDE0055", FixReviewFixture.RuleWithNoFix.Id }, RuleIdsOf(findings));
                Assert.Equal(FixReviewFixture.RuleWithNoFix.Title, findings[3].Title);

                foreach(var fixable in new FindingViewModel[] { findings[0], findings[1] })
                {
                    fixable.IsOpen = true;
                    Assert.NotNull(fixable.Preparation);
                    await fixable.Preparation;
                    Assert.True(fixable.OffersFix);
                }

                foreach(var unfixable in new FindingViewModel[] { findings[2], findings[3] })
                {
                    unfixable.IsOpen = true;
                    Assert.Null(unfixable.Preparation);
                    Assert.True(unfixable.ShowsNoFix);
                }
            }
        }
    }

    /// <summary>
    /// A place that only adds lines has its label, on its first added line, when a finding is at one of the two lines it lies between.
    /// </summary>
    [Fact]
    public void APlaceThatOnlyAddsLinesHasItsLabel()
    {
        var fix = new Fix("a\nb\nc\nd\n"u8.ToArray(), "a\nb\nNEW\nc\nd\n"u8.ToArray())
        {
            Repository = new RepositoryLocation("sample", "sample/.git"),
            File = "Sample.txt",
            RuleId = "T-ADD",
            Patch = "@@ -1,4 +1,5 @@\n a\n b\n+NEW\n c\n d\n"
        };
        var finding = Samples.Finding(new FindingSample
        {
            File = fix.File,
            Line = 3,
            RuleId = fix.RuleId,
            Severity = Severity.Block
        });

        var difference = FixDiff.Read(fix, finding, new Finding[] { finding }, isFolderReview: false);

        var label = Assert.Single(PlaceLabelsOf(difference));

        Assert.Equal("This finding", label.PlaceLabel);
        Assert.True(label.IsAdded);
        Assert.Equal("NEW", label.Text);
    }

    /// <summary>
    /// A fix that replaces the end of a file counts as one place, and its finding is the one this finding label names.
    /// </summary>
    [Fact]
    public void EndOfFileReplacementCountsAsOnePlace()
    {
        var patch = """
            @@ -1 +1 @@
            -class OldName {}
            \ No newline at end of file
            +class NewName {}
            """;
        var fix = new Fix("class OldName {}"u8.ToArray(), "class NewName {}\n"u8.ToArray())
        {
            Repository = new RepositoryLocation("sample", "sample/.git"),
            File = FixReviewFixture.Source,
            RuleId = "IDE0055",
            Patch = patch
        };
        var finding = Samples.Finding(new FindingSample
        {
            File = fix.File,
            Line = 1,
            RuleId = fix.RuleId,
            Severity = Severity.Warn
        });

        var difference = FixDiff.Read(fix, finding, new Finding[] { finding }, isFolderReview: true);
        var labels = PlaceLabelsOf(difference);

        Assert.Equal(2, difference.Count);
        Assert.Equal("This finding", Assert.Single(labels).PlaceLabel);
        Assert.Equal("The fix changes 1 place (+1 −1), every IDE0055 in this file.", fix.DescribeReach(folderReview: true));
    }

    private static List<FixDiffLine> PlaceLabelsOf(IReadOnlyList<FixDiffLine> difference)
    {
        var labels = new List<FixDiffLine>();

        foreach(var line in difference)
        {
            if(line.HasPlaceLabel)
                labels.Add(line);
        }

        return labels;
    }

    private static List<string> RuleIdsOf(IReadOnlyList<FindingViewModel> findings)
    {
        var ids = new List<string>();

        foreach(var finding in findings)
        {
            ids.Add(finding.RuleId);
        }

        return ids;
    }

    private static FindingViewModel SingleFindingAtLine(FileGroupViewModel group, int line)
    {
        var matches = new List<FindingViewModel>();

        foreach(var finding in group.Findings)
        {
            if(finding.Line == line)
                matches.Add(finding);
        }

        return Assert.Single(matches);
    }

    private static List<FindingViewModel> FixedFindingsOf(FileGroupViewModel group)
    {
        var fixedFindings = new List<FindingViewModel>();

        foreach(var finding in group.Findings)
        {
            if(finding.IsFixed)
                fixedFindings.Add(finding);
        }

        return fixedFindings;
    }
}