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
using Xunit;

namespace CF.Integration.Tests;

/// <summary>
/// A fix applied from the command line and from the Review screen: the same bytes are written, the findings it covers are
/// marked, and the counts follow the rule filter.
/// </summary>
public sealed class FixReviewTests
{
    /// <summary>
    /// The fix command and the Review screen apply identical bytes, and the focus moves to the next finding.
    /// </summary>
    [AvaloniaFact]
    public async Task CommandAndReviewApplyIdenticalBytesAndFocusMovesToTheNextFinding()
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
                            Fixes = services.Fixes
                        }, environment);

                        Assert.Equal(ExitCode.Blocked, runner.Run(new string[] { "fix", "IDE0011", FixReviewFixture.Source }));
                        Assert.Contains("Choose a pushed ref with --head, or a range with --base and --head.", error.ToString(), StringComparison.Ordinal);
                        Assert.Equal(0, fixture.Previews);

                        Assert.Equal(ExitCode.Passed, runner.Run(new string[] { "fix", "IDE0011", FixReviewFixture.Source, "--head", "other", "--apply" }));

                        var scopes = shell.Review.Scopes;
                        var lastScope = scopes[scopes.Count - 1];

                        Assert.Equal("refs/heads/other", Assert.Single(lastScope.PushedRefs.Refs).LocalRef);
                        shell.Review.Result = new FixtureReviewResult(fixture, false).Answer;
                        Assert.Contains("Applied the fix to InvoiceTotals.cs. Review again before you push.", output.ToString(), StringComparison.Ordinal);

                        var commandBytes = File.ReadAllBytes(fixture.PathToSource);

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
                            Assert.Equal(FixReviewFixture.After, commandBytes);
                            Assert.Equal(commandBytes, File.ReadAllBytes(fixture.PathToSource));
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
                            Assert.Equal(commandBytes, File.ReadAllBytes(fixture.PathToSource));
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Applying a fix marks only the findings of its own tree, and the counts of a file follow the rule that is chosen.
    /// </summary>
    [AvaloniaFact]
    public async Task ApplyMarksOnlyItsTreeAndFileCountsFollowTheRuleFilter()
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

                Assert.Same(fixable, Assert.Single(FixedFindingsOf(group)));

                foreach(var finding in group.Findings)
                {
                    if(finding == fixable)
                        continue;

                    Assert.True(finding.FileChanged);
                }

                Assert.Equal("1 blocking, 1 warning, 1 fixed", group.SpokenCounts);
                Assert.Contains("covering 1 finding", review.AppliedFixes.Text, StringComparison.Ordinal);

                RuleRows.SingleOf(review.RuleCount, "IDE0055").ChooseCommand.Execute(null);
                group = Assert.Single(review.FileGroups);
                Assert.True(Assert.Single(group.Findings).FileChanged);
                Assert.Equal(0, group.FixedCount);
                Assert.Equal("0 blocking, 1 warning", group.SpokenCounts);

                review.RuleCount.ClearCommand.Execute(null);
                Assert.Equal("1 blocking, 3 warning, 1 fixed", Assert.Single(review.FileGroups).SpokenCounts);
            }
        }
    }

    /// <summary>
    /// A fix that replaces the end of a file counts as one place, and its finding is the one this finding label names.
    /// </summary>
    [Fact]
    public void EndOfFileReplacementCountsAsOnePlace()
    {
        const string patch = """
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
        Assert.Equal("The fix formats the whitespace of this whole file: 1 place (+1 −1).", fix.DescribeReach(folderReview: true));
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