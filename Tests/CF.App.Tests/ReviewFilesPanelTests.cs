using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The Files panel of the Review screen: the files of the push, the staged changes or the folder, the clean files that fold into
/// a disclosure, and the files named when a rule is chosen. The review is a double that answers what the test says.
/// </summary>
public sealed class ReviewFilesPanelTests
{
    /// <summary>
    /// The disclosure counts only the files that were fully reviewed and filters the ones it holds, in the push, the staged
    /// changes and a folder.
    /// </summary>
    /// <param name="choice">The place of the scope in the choices of the screen.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task DisclosureCountsOnlyFullyReviewedFilesAndFiltersTheOnesItHolds(int choice)
    {
        using(var host = new ReviewHost())
        {
            var model = host.Model;

            model.SelectedChoice = model.Choices[choice];
            var paths = TwentyOneFiles();
            var coverage = ReviewedInReverse(paths);

            host.Review.Result = new CleanReviewOfFiles(coverage).Answer;
            await host.RunAsync();

            Assert.Empty(model.Panel.Files);
            Assert.NotNull(model.Panel.Clean);
            Assert.Equal("21 files, all clean", model.Panel.Clean.Name);
            Assert.Equal("No findings in the reviewed changes. Every file is in the Files panel.", model.CleanPushLine);
            Assert.Equal("All 21 clean files are listed.", model.Panel.Clean.ClosingText);

            model.Panel.Clean.FilterText = "billing/file1";
            var matching = PathsContaining(paths, "Billing/File1");

            Assert.Equal(matching, ShownPaths.OfPanel(model.Panel.Clean.VisibleRows));
            Assert.Equal($"{matching.Count} of 21", model.Panel.Clean.FilterCountText);
            Assert.Equal($"{matching.Count} of 21 clean files match.", model.Panel.Clean.ClosingText);
            Assert.True(model.Panel.Clean.FilterShown);
            model.Panel.Clean.FilterText = "nothing";
            Assert.Equal("No file matches “nothing”.", model.Panel.Clean.ClosingText);

            coverage.RemoveAt(0);
            await host.RunAsync();
            Assert.NotNull(model.Panel.Clean);
            Assert.Equal("20 files, all clean", model.Panel.Clean.Name);

            var lastPath = paths[paths.Count - 1];

            coverage.Add(Samples.Reviewed(lastPath));
            coverage.Add(Samples.NotReviewed(lastPath, "some lines could not be read"));
            coverage.Add(new Coverage("src/Skipped.cs", CoverageStatus.Skipped, string.Empty));
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Incomplete,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = paths[0],
                    Line = 1,
                    RuleId = "TEAM001",
                    Severity = Severity.Block
                }) },
                Coverage = coverage
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            await host.RunAsync();

            Assert.False(model.HasCleanPush);
            var disclosure = Assert.IsType<CleanFilesViewModel>(model.Panel.Clean);

            Assert.Equal("19 more files, all clean", disclosure.Name);
            Assert.Equal(paths.Skip(1).Take(19), ShownPaths.OfPanel(disclosure.Rows));
            Assert.Equal("All 19 clean files are listed.", disclosure.ClosingText);
            Assert.Equal(paths[0], choice == 2 ? model.FileGroups[0].Path : model.Panel.Files[0].Path);
            Assert.Equal(lastPath, PanelFiles.SingleWithReason(model.Panel.Files, "some lines could not be read").Path);
            Assert.True(PanelFiles.SingleWithPath(model.Panel.Files, "src/Skipped.cs").IsNotReviewed);
        }
    }

    /// <summary>
    /// Choosing a rule in a folder review keeps every file of the folder listed once, the clean ones in the disclosure, and
    /// clearing the rule puts the files back as they were.
    /// </summary>
    [Fact]
    public async Task ChoosingARuleKeepsEveryFileOfTheFolderListedOnce()
    {
        using(var host = new ReviewHost())
        {
            var model = host.Model;

            model.SelectedChoice = model.Choices[2];
            var coverage = new List<Coverage> { Samples.Reviewed("src/a.cs"), Samples.Reviewed("src/b.cs") };

            for(var i = 1; i <= 10; i++)
            {
                coverage.Add(Samples.Reviewed($"src/Clean{i:D2}.cs"));
            }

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
                        File = "src/a.cs",
                        Line = 9,
                        RuleId = "TEAM002",
                        Severity = Severity.Warn
                    }),
                    Samples.Finding(new FindingSample
                    {
                        File = "src/b.cs",
                        Line = 4,
                        RuleId = "TEAM002",
                        Severity = Severity.Warn
                    })
                },
                Coverage = coverage
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            await host.RunAsync();

            RuleRows.SingleOf(model.RuleCount, "TEAM001").ChooseCommand.Execute(null);

            var listed = ShownPaths.OfGroups(model.FileGroups);

            listed.AddRange(ShownPaths.OfPanel(model.Panel.Files));
            listed.AddRange(ShownPaths.OfPanel(model.Panel.Clean.Rows));
            listed.Sort(StringComparer.Ordinal);

            Assert.Equal(SortedNamesOf(coverage), listed);
            var other = Assert.Single(model.Panel.Files);

            Assert.Equal("src/b.cs", other.Path);
            Assert.False(other.IsClean);
            Assert.False(other.IsNotReviewed);
            Assert.Equal("12 in this folder, 1 with findings of TEAM001", model.Panel.Head);
            Assert.Equal("All 10 clean files are listed.", model.Panel.Clean.ClosingText);

            model.RuleCount.ClearCommand.Execute(null);

            Assert.Empty(model.Panel.Files);
            Assert.Equal("12 in this folder, 2 with findings", model.Panel.Head);
        }
    }

    /// <summary>
    /// A finding that names no file is shown but not counted or listed as a file of the Files panel.
    /// </summary>
    /// <param name="choice">The place of the scope in the choices of the screen.</param>
    /// <param name="head">The head the Files panel is expected to have.</param>
    /// <param name="panelPaths">The files the Files panel is expected to list.</param>
    [Theory]
    [InlineData(0, "2 in this push, 1 with findings", new string[] { "src/a.cs", "src/b.cs" })]
    [InlineData(1, "2 staged, 1 with findings", new string[] { "src/a.cs", "src/b.cs" })]
    [InlineData(2, "2 in this folder, 1 with findings", new string[] { "src/b.cs" })]
    public async Task AFindingWithNoFileIsNotCountedOrListedAsAFile(int choice, string head, string[] panelPaths)
    {
        using(var host = new ReviewHost())
        {
            var model = host.Model;

            model.SelectedChoice = model.Choices[choice];
            var noFile = new Finding
            {
                RuleId = "CS0246",
                Source = FindingSource.Compiler,
                Severity = Severity.Block,
                Language = "csharp",
                Message = "The type could not be found."
            };
            var findings = new Finding[] { Samples.Finding(new FindingSample
            {
                File = "src/a.cs",
                Line = 3,
                RuleId = "TEAM001",
                Severity = Severity.Block
            }), noFile };
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = findings,
                Coverage = new Coverage[] { Samples.Reviewed("src/a.cs"), Samples.Reviewed("src/b.cs") }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;

            await host.RunAsync();

            Assert.Equal(2, model.FileGroups.Count);
            Assert.True(AnyGroupHasFindingOfRule(model.FileGroups, "CS0246"));
            Assert.Equal(panelPaths, ShownPaths.OfPanel(model.Panel.Files));
            Assert.Equal(head, model.Panel.Head);
            Assert.Equal("1 file with findings, and findings with no file", model.FilesLine);
        }
    }

    /// <summary>
    /// A push of a few files shows no card for clean files.
    /// </summary>
    [AvaloniaFact]
    public async Task AShortPushShowsNoCleanFilesCard()
    {
        using(var host = new ReviewHost())
        {
            var view = new ReviewView { DataContext = host.Model };

            using(var window = new ViewHost(view, 1440, 900))
            {
                var coverage = new Coverage[] { Samples.Reviewed("src/A.cs"), Samples.Reviewed("src/B.cs") };
                var result = Samples.Result(new ResultSample
                {
                    Outcome = ReviewOutcome.Blocked,
                    Findings = new Finding[] { Samples.Finding(new FindingSample
                    {
                        File = "src/A.cs",
                        Line = 1,
                        RuleId = "TEAM001",
                        Severity = Severity.Block
                    }) },
                    Coverage = coverage
                });

                host.Review.Result = new FixedReviewResult(result).Answer;
                await host.RunAsync();
                window.Pump();

                Assert.Null(host.Model.Panel.Clean);
                Assert.Null(window.Find<Panel>(new VisibleControlWithName("Card").Matches));
            }
        }
    }

    /// <summary>
    /// The disclosure of the clean files opens with the keyboard, keeps the focus on its button, reads as expanded and collapsed to a
    /// screen reader, and gives the focus back when it closes.
    /// </summary>
    [AvaloniaFact]
    public async Task CleanFilesDisclosureKeepsAndRestoresKeyboardFocus()
    {
        using(var host = new ReviewHost())
        {
            var model = host.Model;
            var view = new ReviewView { DataContext = model };

            using(var window = new ViewHost(view, 1440, 900))
            {
                var coverage = new List<Coverage>();

                for(var i = 0; i < 62; i++)
                {
                    coverage.Add(Samples.Reviewed($"src/{i:D2}.cs"));
                }

                var result = Samples.Result(new ResultSample
                {
                    Outcome = ReviewOutcome.Blocked,
                    Findings = new Finding[] { Samples.Finding(new FindingSample
                    {
                        File = "src/00.cs",
                        Line = 1,
                        RuleId = "TEAM001",
                        Severity = Severity.Block
                    }) },
                    Coverage = coverage
                });

                host.Review.Result = new FixedReviewResult(result).Answer;
                await host.RunAsync();
                window.Pump();

                var disclosure = Assert.IsType<Expander>(window.Find<Expander>(new VisibleControlWithName("Disclosure").Matches));
                var automation = Assert.IsType<IExpandCollapseProvider>(ControlAutomationPeer.CreatePeerForElement(disclosure), exactMatch: false);
                var button = Assert.IsType<ToggleButton>(window.Find<ToggleButton>(new VisibleControlWithClass("disclosure").Matches));

                Assert.Equal(ExpandCollapseState.Collapsed, automation.ExpandCollapseState);
                button.Focus(NavigationMethod.Tab);
                window.Press(PhysicalKey.Space);
                Assert.True(button.IsFocused);
                Assert.True(model.Panel.Clean.IsExpanded);
                Assert.Equal(ExpandCollapseState.Expanded, automation.ExpandCollapseState);

                window.Pump();
                Assert.True(model.Panel.Clean.FilterShown);
                window.Press(PhysicalKey.Tab);
                Assert.Equal("Filter", Assert.IsType<TextBox>(FocusedElement.In(window)).Name);
                window.Press(PhysicalKey.Tab);
                var scroller = Assert.IsType<ScrollViewer>(FocusedElement.In(window));

                Assert.Equal("CleanScroller", scroller.Name);
                window.Press(PhysicalKey.End);
                Assert.True(scroller.Offset.Y > 0);
                automation.Collapse();
                window.Pump();
                Assert.True(button.IsFocused);
                Assert.False(model.Panel.Clean.IsExpanded);
            }
        }
    }

    private static List<string> TwentyOneFiles()
    {
        var paths = new List<string>();

        for(var index = 1; index <= 21; index++)
        {
            var folder = index % 2 == 0 ? "Billing" : "Orders";

            paths.Add($"src/{folder}/File{index:D2}.cs");
        }

        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    private static List<Coverage> ReviewedInReverse(List<string> paths)
    {
        var coverage = new List<Coverage>();

        for(var i = paths.Count - 1; i >= 0; i--)
        {
            coverage.Add(Samples.Reviewed(paths[i]));
        }

        return coverage;
    }

    private static List<string> PathsContaining(IReadOnlyList<string> paths, string text)
    {
        var matching = new List<string>();

        foreach(var path in paths)
        {
            if(path.Contains(text, StringComparison.Ordinal))
                matching.Add(path);
        }

        return matching;
    }

    private static List<string> SortedNamesOf(IReadOnlyList<Coverage> coverage)
    {
        var names = new List<string>();

        foreach(var entry in coverage)
        {
            names.Add(entry.What);
        }

        names.Sort(StringComparer.Ordinal);
        return names;
    }

    private static bool AnyGroupHasFindingOfRule(IReadOnlyList<FileGroupViewModel> groups, string ruleId)
    {
        foreach(var group in groups)
        {
            foreach(var finding in group.Findings)
            {
                if(string.CompareOrdinal(finding.RuleId, ruleId) == 0)
                    return true;
            }
        }

        return false;
    }
}