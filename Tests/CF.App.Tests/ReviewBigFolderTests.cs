using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The Review screen over a folder review of 5,000 findings in 400 files: it makes only the rows that are in view, and the rows it
/// shows are the right ones after each change. The review is a double that answers what the test says.
/// </summary>
public sealed class ReviewBigFolderTests
{
    private static int BigFindings { get; } = 5000;

    private static int BigFiles { get; } = 400;

    /// <summary>
    /// A folder review with thousands of findings makes only the rows in view, also after it scrolls to the last finding.
    /// </summary>
    [AvaloniaFact]
    public async Task BigFolderReviewMakesOnlyTheRowsInView()
    {
        using(var host = BigFolderReview(out var model))
        {
            var view = new ReviewView { DataContext = model };

            using(var window = new ViewHost(view, 1440, 900))
            {
                await host.RunAsync();
                model.ToggleAllCommand.Execute(null);
                window.Pump();

                var rows = view.FindControl<ItemsControl>("Rows");
                var panel = FirstVirtualizingPanel(rows);

                Assert.NotNull(panel);
                Assert.Equal(BigFindings + BigFiles + 2, model.Items.Count);
                Assert.InRange(panel.Children.Count, 1, 119);

                var lastGroup = model.FileGroups[model.FileGroups.Count - 1];
                var last = lastGroup.Findings[lastGroup.Findings.Count - 1];

                rows.ScrollIntoView(model.Items.Count - 1);
                window.Pump();

                var lastRow = window.Find<Button>(new ControlShowingData(last).Matches);

                Assert.NotNull(lastRow);
                Assert.Contains(last.Message, AutomationProperties.GetName(lastRow), StringComparison.Ordinal);
                Assert.InRange(panel.Children.Count, 1, 119);
            }
        }
    }

    /// <summary>
    /// After a group opens, a finding opens, the group closes, a rule is chosen and every group opens, the rows the window shows are
    /// the ones the screen lists, in their order.
    /// </summary>
    [AvaloniaFact]
    public async Task BigFolderReviewShowsTheRightRowsAfterEveryChange()
    {
        using(var host = BigFolderReview(out var model))
        {
            var view = new ReviewView { DataContext = model };

            using(var window = new ViewHost(view, 1440, 3000))
            {
                await host.RunAsync();
                window.Pump();
                var first = model.FileGroups[0];
                var second = model.FileGroups[1];

                Assert.Equal(new object[] { first, second }, RowsInOrder(window).Take(2));

                first.ToggleCommand.Execute(null);
                window.Pump();
                Assert.Equal(first.Findings.Count, first.Findings.Distinct().ToList().Count);
                Assert.Equal(new object[] { first }.Concat(first.Findings).Append(second), RowsInOrder(window).Take(first.Findings.Count + 2));

                var finding = first.Findings[0];

                finding.ToggleCommand.Execute(null);
                window.Pump();
                var code = window.FindAll<TextBlock>(new TextBlockOfRuns("// reviewed line 1").Matches);

                Assert.NotEmpty(code);
                Assert.True(AnyButtonShows(window.FindAll<Button>(new VisibleControlNamed("Copy as a prompt").Matches), finding.Copy));

                first.ToggleCommand.Execute(null);
                window.Pump();
                Assert.Equal(new object[] { first, second }, RowsInOrder(window).Take(2));

                RuleRows.SingleOf(model.RuleCount, "TEAM001").ChooseCommand.Execute(null);
                window.Pump();
                Assert.Equal(BigFiles / 2, model.FileGroups.Count);

                foreach(var group in model.FileGroups)
                {
                    Assert.Equal(0, FileNumberOf(group) % 2);
                }

                Assert.Equal(new object[] { model.FileGroups[0], model.FileGroups[1], model.FileGroups[2] }, RowsInOrder(window).Take(3));
                model.ToggleAllCommand.Execute(null);
                window.Pump();
                Assert.False(ListsFindingOfRule(RowsInOrder(window), "TEAM002"));
            }
        }
    }

    /// <summary>
    /// A folder review of 5,000 findings in 400 files (even files have the rule TEAM001, odd files TEAM002); the first file's text is known.
    /// </summary>
    private static ReviewHost BigFolderReview(out ReviewViewModel model)
    {
        var host = new ReviewHost();
        var findings = new List<Finding>();

        for(var i = 0; i < BigFindings; i++)
        {
            findings.Add(Samples.Finding(new FindingSample
            {
                File = $"src/f{i % BigFiles:D4}.cs",
                Line = (i / BigFiles) + 1,
                RuleId = i % 2 == 0 ? "TEAM001" : "TEAM002",
                Severity = i % 2 == 0 ? Severity.Block : Severity.Warn,
                Message = $"Message {i}"
            }));
        }

        var coverage = new List<Coverage>();

        for(var i = 0; i < BigFiles; i++)
        {
            coverage.Add(Samples.Reviewed($"src/f{i:D4}.cs"));
        }

        var text = ReviewedText.CommentLines("reviewed line", 20);
        var result = Samples.Result(new ResultSample
        {
            Outcome = ReviewOutcome.Blocked,
            Findings = findings,
            Coverage = coverage,
            Sources = new Dictionary<string, string>(StringComparer.Ordinal) { ["src/f0000.cs"] = text }
        });

        host.Review.Result = new FixedReviewResult(result).Answer;
        model = host.Model;
        model.SelectedChoice = model.Choices[2];
        return host;
    }

    private static VirtualizingStackPanel FirstVirtualizingPanel(Visual root)
    {
        foreach(var visual in root.GetVisualDescendants())
        {
            if(visual is VirtualizingStackPanel panel)
                return panel;
        }

        return null;
    }

    /// <summary>
    /// The files' lines and findings that exist as controls, from the top of the window down.
    /// </summary>
    private static List<object> RowsInOrder(ViewHost window)
    {
        var rows = new List<RowOnScreen>();

        foreach(var button in window.FindAll<Button>(IsFileLineOrFindingHead))
        {
            var top = button.TranslatePoint(default, window.Window).Value.Y;

            rows.Add(new RowOnScreen(top, button.DataContext));
        }

        StableSort.Sort(rows, CompareByTop);

        var data = new List<object>();

        foreach(var row in rows)
        {
            data.Add(row.Data);
        }

        return data;
    }

    private static bool IsFileLineOrFindingHead(Button button)
    {
        return (button.Classes.Contains("fileline") || button.Classes.Contains("findinghead")) && button.IsEffectivelyVisible;
    }

    private static int CompareByTop(RowOnScreen first, RowOnScreen second)
    {
        return first.Top.CompareTo(second.Top);
    }

    private static bool AnyButtonShows(IReadOnlyList<Button> buttons, object data)
    {
        foreach(var button in buttons)
        {
            if(ReferenceEquals(button.DataContext, data))
                return true;
        }

        return false;
    }

    private static bool ListsFindingOfRule(IReadOnlyList<object> rows, string ruleId)
    {
        foreach(var row in rows)
        {
            if(row is FindingViewModel finding && string.CompareOrdinal(finding.RuleId, ruleId) == 0)
                return true;
        }

        return false;
    }

    private static int FileNumberOf(FileGroupViewModel group)
    {
        var number = group.Path.AsSpan(group.Path.Length - 7, 4);

        return int.Parse(number, CultureInfo.InvariantCulture);
    }
}