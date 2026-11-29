using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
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
/// The Review screen for a person who uses the keyboard, and in a narrow window: what the run button says while a review runs, the
/// way through the files, the findings and the rule counts, and the way to the list of files when the window has room for one pane.
/// </summary>
public sealed class ReviewKeyboardTests
{
    /// <summary>
    /// A person can run a review, go through its files, fold and open its findings, open a rule and choose a rule, all with the keyboard.
    /// </summary>
    [AvaloniaFact]
    public async Task KeyboardUserCanInspectReview()
    {
        using(var host = new ReviewHost())
        {
            using(var release = new ManualResetEventSlim())
            {
                var result = Samples.Result(new ResultSample
                {
                    Outcome = ReviewOutcome.Blocked,
                    Findings = new Finding[]
                    {
                        Samples.Finding(new FindingSample
                        {
                            File = "a.cs",
                            Line = 3,
                            RuleId = "TEAM001",
                            Severity = Severity.Block
                        }),
                        Samples.Finding(new FindingSample
                        {
                            File = "a.cs",
                            Line = 9,
                            RuleId = "TEAM002",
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

                host.Review.Result = new GatedReviewResult(release, result).Answer;
                var model = host.Model;
                var view = new ReviewView { DataContext = model };

                using(var window = new ViewHost(view, 1500, 900))
                {
                    view.FocusRunButton();
                    var run = window.Find<Button>(IsRunButton);
                    var width = run.Bounds.Width;

                    try
                    {
                        window.Press(PhysicalKey.Enter);

                        Assert.True(run.IsEffectivelyVisible);
                        Assert.Equal("Reviewing, busy", AutomationProperties.GetName(run));
                        Assert.True(width > 0);
                        Assert.Equal(width, run.Bounds.Width);
                    }
                    finally
                    {
                        release.Set();
                    }

                    await Signals.Until(model, new ReviewResultShown(model).IsMet);
                    window.Pump();

                    Assert.Single(host.Review.Scopes);
                    var panelFiles = window.FindAll<Button>(new VisibleControlWithClass("panelfile").Matches);

                    Assert.Equal(2, panelFiles.Count);
                    panelFiles[0].Focus(NavigationMethod.Tab);
                    window.Press(PhysicalKey.ArrowDown);
                    Assert.True(ReferenceEquals(FocusedElement.In(window), panelFiles[1]));
                    window.Press(PhysicalKey.ArrowUp);
                    Assert.True(ReferenceEquals(FocusedElement.In(window), panelFiles[0]));

                    var foldAll = window.Find<Button>(new ControlWithName("OpenAllButton").Matches);

                    Assert.Equal("Fold all", AutomationProperties.GetName(foldAll));
                    foldAll.Focus(NavigationMethod.Tab);
                    window.Press(PhysicalKey.Enter);

                    foreach(var group in model.FileGroups)
                    {
                        Assert.False(group.IsOpen);
                    }

                    Assert.Equal("Open all", model.OpenAllText);

                    var fileLine = view.FileLineButtons()[0];

                    fileLine.Focus(NavigationMethod.Tab);
                    window.Press(PhysicalKey.ArrowRight);
                    Assert.True(model.FileGroups[0].IsOpen);
                    window.Pump();
                    var action = window.Find<Button>(new VisibleControlNamed("Open the rule").Matches);

                    Assert.NotNull(action);
                    action.Focus(NavigationMethod.Tab);
                    window.Press(PhysicalKey.Enter);
                    Assert.NotEmpty(host.ShownRules);

                    model.SelectedChoice = model.Choices[2];
                    view.FocusRunButton();
                    window.Press(PhysicalKey.Enter);
                    await Signals.Until(model, new ReviewResultShown(model).IsMet);
                    window.Pump();
                    var rows = window.FindAll<Button>(new VisibleControlWithClass("rulerow").Matches);

                    Assert.Equal(model.RuleCount.Rows.Count, rows.Count);
                    rows[0].Focus(NavigationMethod.Tab);
                    window.Press(PhysicalKey.Enter);
                    Assert.Equal(model.RuleCount.Rows[0].RuleId, model.RuleCount.ChosenRule);
                    window.Press(PhysicalKey.Escape);
                    Assert.Null(model.RuleCount.ChosenRule);
                }
            }
        }
    }

    /// <summary>
    /// In a narrow window the files of the push are behind a button, and the button opens a list of them that can be reached with the keyboard.
    /// </summary>
    [AvaloniaFact]
    public async Task NarrowReviewCanRevealItsFileList()
    {
        using(var host = new ReviewHost())
        {
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = "src/a.cs",
                    Line = 3,
                    RuleId = "TEAM001",
                    Severity = Severity.Block
                }) },
                Coverage = new Coverage[] { Samples.Reviewed("src/a.cs"), Samples.Reviewed("src/b.cs") }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            var model = host.Model;
            var view = new ReviewView { DataContext = model };

            using(var window = new ViewHost(view, 700, 900))
            {
                await host.RunAsync();
                window.Pump();

                Assert.True(model.Pane.IsOnePane);
                Assert.False(model.Pane.IsListed);
                Assert.Empty(window.FindAll<Button>(new VisibleControlWithClass("panelfile").Matches));

                view.FindControl<ItemsControl>("Rows").ScrollIntoView(model.Items.Count - 1);
                window.Pump();
                var toggle = window.Find<Button>(new VisibleControlNamed("Show the files of this push").Matches);

                Assert.NotNull(toggle);
                toggle.Focus(NavigationMethod.Tab);
                window.Press(PhysicalKey.Enter);

                Assert.True(model.Pane.IsListed);
                var file = Assert.Single(window.FindAll<Button>(new VisibleControlWithClass("panelfile").Matches));

                Assert.StartsWith("src/a.cs", AutomationProperties.GetName(file), StringComparison.Ordinal);
            }
        }
    }

    private static bool IsRunButton(Button button)
    {
        return button.IsEffectivelyVisible && (button.Name == "RunButton" || button.Name == "BlockRunButton");
    }
}