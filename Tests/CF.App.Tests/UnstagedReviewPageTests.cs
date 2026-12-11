using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The fourth choice of the Review screen, Unstaged changes: where it stands in the bar at both widths, how the keyboard reaches it,
/// that nothing is looked up before Run, and what each outcome of the one call to the review shows. The review answers from a test
/// service.
/// </summary>
public sealed class UnstagedReviewPageTests
{
    private static double WideWindow { get; } = 1500;

    private static double NarrowWindow { get; } = 760;

    private static string ScreenshotVariable { get; } = "CF_SCREENSHOTS";

    /// <summary>
    /// The new choice comes after the three there were, which keep their places. Choosing it reads nothing: no push, no index and no
    /// review; the page shows the state before the first run, with Review now in its head and the rules line from the rules.
    /// </summary>
    [AvaloniaFact]
    public async Task TheFourthChoiceIsAppendedAndChoosingItLooksNothingUp()
    {
        using(var host = new ReviewHost())
        {
            var staged = new CountedStagedLookup();
            var model = host.Model;

            host.Review.StagedNow = staged.Answer;
            await model.RefreshAsync();
            var pushLookups = host.Review.PushScopeAsked;

            Assert.Equal(new string[] { "The push", "Staged changes", "A folder", "Unstaged changes" }, LabelsOf(model.Choices));
            Assert.Equal("Staged changes, what the next commit would record", model.Choices[1].SpokenName);
            Assert.Equal("A folder", model.Choices[2].SpokenName);
            Assert.Equal("Unstaged changes, what you changed on disk since the last git add", model.Choices[3].SpokenName);
            Assert.True(model.Choices[3].IsUnstaged);

            model.SelectedChoice = model.Choices[3];
            await model.RefreshAsync();
            model.ShowRulesLine(new RulesOn(4, 3));

            Assert.Equal(ReviewKind.Unstaged, model.ChosenKind);
            Assert.True(model.IsUnstagedChosen);
            Assert.Equal(VerdictKind.UnstagedReady, model.Verdict.Kind);
            Assert.Equal("Not reviewed yet", model.Verdict.Heading);
            Assert.Equal("git add", model.Verdict.LeadCode);
            Assert.True(model.Verdict.ShowsIdleUnstagedGlyph);
            Assert.False(model.Verdict.ShowsIdleStagedGlyph);
            Assert.True(model.Run.ShowsResultEmpty);
            Assert.False(model.Run.ShowsInBar);
            Assert.True(model.Run.ShowsReadyRules);
            Assert.Equal("Review now", model.Run.Text);
            Assert.Empty(model.Verdict.Facts);
            Assert.Empty(host.Review.Scopes);
            Assert.Equal(pushLookups, host.Review.PushScopeAsked);
            Assert.Equal(0, staged.Count);
        }
    }

    /// <summary>
    /// A run with a blocking finding and a file that could not be checked keeps the blocking verdict and lists the reason. The tile
    /// is the blocking one with the unstaged glyph, the first fact says what was read, a file the result names as added carries
    /// "new", and the rail's count stays the push's. Moving the choice away and back shows the same result.
    /// </summary>
    [AvaloniaFact]
    public async Task ABlockingRunShowsItsReasonsAndItsNewFile()
    {
        using(var host = new ReviewHost())
        {
            var staged = new CountedStagedLookup();
            var model = host.Model;
            var coverage = new List<Coverage>
            {
                Samples.Reviewed("src/New.cs"),
                Samples.NotReviewed("src/Ledger.cs", "The file changed while it was read.")
            };

            host.Review.StagedNow = staged.Answer;
            host.Review.Result = new FixedReviewResult(UnstagedResult(ReviewOutcome.Blocked, Blocking("src/New.cs", 3), coverage)).Answer;
            model.SelectedChoice = model.Choices[3];
            var pushLookups = host.Review.PushScopeAsked;

            await host.RunAsync();

            Assert.Equal(ScopeKind.Unstaged, Assert.Single(host.Review.Scopes).Kind);
            Assert.Equal(pushLookups, host.Review.PushScopeAsked);
            Assert.Equal(0, staged.Count);
            Assert.Equal(VerdictKind.UnstagedFindings, model.Verdict.Kind);
            Assert.Equal("1 blocking finding in the unstaged changes", model.Verdict.Heading);
            Assert.True(model.Verdict.ShowsBlockTile);
            Assert.True(model.Verdict.ShowsBlockUnstagedGlyph);
            Assert.False(model.Verdict.ShowsBlockStagedGlyph);
            Assert.False(model.Verdict.ShowsWarnStagedGlyph);
            Assert.True(model.Verdict.Facts[0].IsUnstaged);
            Assert.Equal("On disk, against the staged copy", model.Verdict.Facts[0].Text);
            Assert.True(model.Reasons.HasAny);
            Assert.Equal("src/Ledger.cs", Assert.Single(model.Reasons.All).About);
            Assert.Equal("2 changed, 1 with findings", model.Panel.Head);
            Assert.Equal(0, model.BlockingCount);
            Assert.Equal("Review again", model.Run.Text);

            var added = PanelFile(model.Panel.Files, "src/New.cs");
            var changed = PanelFile(model.Panel.Files, "src/Ledger.cs");

            Assert.True(added.IsNew);
            Assert.StartsWith("src/New.cs, new, ", added.SpokenName, StringComparison.Ordinal);
            Assert.False(changed.IsNew);

            var group = Assert.Single(model.FileGroups);

            Assert.True(group.IsNew);
            Assert.StartsWith("src/New.cs, new, ", group.SpokenName, StringComparison.Ordinal);

            var shown = model.Verdict;

            model.SelectedChoice = model.Choices[1];
            model.SelectedChoice = model.Choices[3];

            Assert.Same(shown, model.Verdict);
            Assert.Single(host.Review.Scopes);
        }
    }

    /// <summary>
    /// With the keyboard alone: Enter on Review now runs, a run that finds nothing offers the staged changes and keeps Review again in
    /// the bar, Space on Review again runs once more, and Enter on "Review staged changes instead" moves the choice and runs nothing.
    /// </summary>
    [AvaloniaFact]
    public async Task AnEmptyRunCanRunAgainAndOffersTheStagedChanges()
    {
        using(var host = new ReviewHost())
        {
            var model = host.Model;
            var view = new ReviewView { DataContext = model };

            host.Review.Result = new FixedReviewResult(UnstagedResult(ReviewOutcome.Clean, new List<Finding>(), new List<Coverage>())).Answer;

            using(var window = new ViewHost(view, WideWindow, 900))
            {
                model.SelectedChoice = model.Choices[3];
                window.Pump();
                view.FocusRunButton();
                Assert.Equal("StagedRunButton", ((Control)FocusedElement.In(window)).Name);

                window.Press(PhysicalKey.Enter);
                await Signals.Until(model, new RunsSettled(host.Review, model, 1).Holds);
                window.Pump();

                Assert.Equal(VerdictKind.NothingUnstaged, model.Verdict.Kind);
                Assert.Equal("No unstaged changes to review", model.Verdict.Heading);
                Assert.True(model.Run.ShowsResultEmpty);
                Assert.True(model.Run.ShowsInBar);
                Assert.True(model.Run.IsSecond);
                Assert.Equal("Review again", model.Run.Text);
                Assert.True(window.Find<Button>(new ControlWithName("StagedInsteadButton").Matches).IsEffectivelyVisible);

                view.FocusRunButton();
                Assert.Equal("RunButton", ((Control)FocusedElement.In(window)).Name);
                window.Press(PhysicalKey.Space);
                await Signals.Until(model, new RunsSettled(host.Review, model, 2).Holds);
                window.Pump();

                Assert.Equal(2, host.Review.Scopes.Count);
                Assert.Equal(ScopeKind.Unstaged, host.Review.Scopes[1].Kind);
                Assert.Equal(VerdictKind.NothingUnstaged, model.Verdict.Kind);

                var instead = window.Find<Button>(new ControlWithName("StagedInsteadButton").Matches);

                Assert.Equal("Review staged changes instead", AutomationProperties.GetName(instead));
                instead.Focus(NavigationMethod.Tab);
                window.Press(PhysicalKey.Enter);

                Assert.Same(model.Choices[1], model.SelectedChoice);
                Assert.Equal(2, host.Review.Scopes.Count);
            }
        }
    }

    /// <summary>
    /// At both widths the choice is one tab stop: Right from "A folder" reaches "Unstaged changes" and stops there, Left goes back,
    /// and moving starts nothing. From 1304 wide the four segments are 180 each on the bar's one line; in one pane the choice takes
    /// the bar's second line in four equal segments with no icons. Each label, the chosen one in bold, fits inside its segment.
    /// </summary>
    [AvaloniaFact]
    public void TheKeyboardReachesTheFourthChoiceAndItFitsAtBothWidths()
    {
        foreach(var width in new double[] { WideWindow, NarrowWindow })
        {
            using(var host = new ReviewHost())
            {
                var model = host.Model;
                var view = new ReviewView { DataContext = model };

                using(var window = new ViewHost(view, width, 900))
                {
                    var choice = window.Find<SegmentedList>(new ControlWithName("Choice").Matches);

                    model.SelectedChoice = model.Choices[2];
                    window.Pump();
                    Assert.True(choice.ContainerFromIndex(2).Focus(NavigationMethod.Tab));

                    window.Press(PhysicalKey.ArrowRight);
                    Assert.Same(model.Choices[3], model.SelectedChoice);
                    Assert.True(window.HasFocusWithin(choice.ContainerFromIndex(3)));

                    window.Press(PhysicalKey.ArrowRight);
                    Assert.Same(model.Choices[3], model.SelectedChoice);

                    window.Press(PhysicalKey.ArrowLeft);
                    Assert.Same(model.Choices[2], model.SelectedChoice);

                    window.Press(PhysicalKey.ArrowRight);
                    Assert.Same(model.Choices[3], model.SelectedChoice);
                    Assert.Empty(host.Review.Scopes);

                    AssertBarLayout(view, choice, width >= 1304);
                }
            }
        }
    }

    /// <summary>
    /// A run belongs to the kind chosen when it started: when the choice moves away while it runs, its result goes to the unstaged
    /// state and the page shown stays the push's. Moving back shows the result.
    /// </summary>
    [AvaloniaFact]
    public async Task ARunBelongsToTheKindItStartedFor()
    {
        using(var host = new ReviewHost())
        {
            using(var gate = new ManualResetEventSlim())
            {
                var model = host.Model;
                var coverage = new List<Coverage> { Samples.Reviewed("src/Invoice.cs") };

                host.Review.Gate = gate;
                host.Review.Result = new FixedReviewResult(UnstagedResult(ReviewOutcome.Blocked, Blocking("src/Invoice.cs", 8), coverage)).Answer;
                model.SelectedChoice = model.Choices[3];

                var run = model.RunCommand.ExecuteAsync(null);

                host.Review.Entered.Wait(TimeSpan.FromSeconds(60));
                model.SelectedChoice = model.Choices[0];
                gate.Set();
                await run;

                Assert.Equal(ReviewKind.Push, model.ChosenKind);
                Assert.False(model.Verdict.IsUnstaged);
                Assert.NotEqual(VerdictKind.Running, model.Verdict.Kind);
                Assert.False(model.HasResult);
                Assert.Empty(model.FileGroups);
                Assert.Equal(0, model.BlockingCount);

                model.SelectedChoice = model.Choices[3];

                Assert.Equal(VerdictKind.UnstagedFindings, model.Verdict.Kind);
                Assert.True(model.HasResult);
                Assert.Equal("src/Invoice.cs", Assert.Single(model.FileGroups).Path);
                Assert.Single(host.Review.Scopes);
            }
        }
    }

    /// <summary>
    /// A lookup of the push or of the index that ends after the choice moved to the unstaged changes changes nothing on that page.
    /// </summary>
    [AvaloniaFact]
    public async Task ALateLookupDoesNotReplaceTheUnstagedPage()
    {
        using(var host = new ReviewHost())
        {
            using(var release = new ManualResetEventSlim())
            {
                var model = host.Model;
                var push = new GatedPushLookup(release);

                host.Review.PushScope = push.Answer;
                var pushLookup = model.RefreshAsync();

                push.Entered.Wait(TimeSpan.FromSeconds(60));
                model.SelectedChoice = model.Choices[3];
                release.Set();
                await pushLookup;
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(VerdictKind.UnstagedReady, model.Verdict.Kind);
            }

            using(var release = new ManualResetEventSlim())
            {
                var model = host.Model;

                host.Review.StagedNow = new GatedStagedAnswer(release, new StagedAnswer { Staged = new string[] { "a.cs" } }).Answer;
                model.SelectedChoice = model.Choices[1];
                var stagedLookup = model.RefreshAsync();

                model.SelectedChoice = model.Choices[3];
                release.Set();
                await stagedLookup;
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(VerdictKind.UnstagedReady, model.Verdict.Kind);
                Assert.Empty(host.Review.Scopes);
            }
        }
    }

    /// <summary>
    /// A settings file that cannot be used shows the banner that offers to open it, and an unexpected failure the banner that says
    /// so; in both the page keeps the state it had before the run and the button keeps its words.
    /// </summary>
    [AvaloniaFact]
    public async Task BadSettingsAndAFailureKeepTheStateBeforeTheRun()
    {
        using(var host = new ReviewHost())
        {
            var model = host.Model;

            host.Review.Failure = new SettingsException("The value of severity must be block or warn.", 4, 17);
            model.SelectedChoice = model.Choices[3];

            await host.RunAsync();

            Assert.Equal("commitfence.json (in the working folder)(4,17): The value of severity must be block or warn.", model.BannerText);
            Assert.True(model.BannerOffersSettingsFile);
            Assert.Equal(VerdictKind.UnstagedReady, model.Verdict.Kind);
            Assert.False(model.HasResult);
            Assert.Equal("Review now", model.Run.Text);

            host.Review.Failure = new InvalidOperationException("The disk went away.");
            await host.RunAsync();

            Assert.StartsWith("The review failed unexpectedly.", model.BannerText, StringComparison.Ordinal);
            Assert.False(model.BannerOffersSettingsFile);
            Assert.Equal(VerdictKind.UnstagedReady, model.Verdict.Kind);
            Assert.Equal(2, host.Review.Scopes.Count);
        }
    }

    /// <summary>
    /// Before the first run the rules line is neutral: the unstaged changes are no push, so it says "4 block", not "4 block a push".
    /// </summary>
    [AvaloniaFact]
    public void ThePreRunRulesLineIsNeutral()
    {
        using(var host = new ReviewHost())
        {
            var model = host.Model;
            var view = new ReviewView { DataContext = model };

            using(var window = new ViewHost(view, WideWindow, 900))
            {
                model.ShowRulesLine(new RulesOn(4, 3));
                model.SelectedChoice = model.Choices[3];
                window.Pump();

                Assert.NotNull(window.Find<TextBlock>(new VisibleText("7 rules on: 4 block, 3 only warn").Matches));
                Assert.Empty(window.FindAll<TextBlock>(new VisibleTextContaining("a push").Matches));
            }
        }
    }

    /// <summary>
    /// A run whose review is held back: pressed in the head before the first run, and pressed in the bar after a result, at both
    /// widths. While it runs the pressed button stays where it was, as wide, busy, focused and named "Reviewing, busy"; the head says
    /// "Reviewing" and "Reading unstaged changes, then checking them."; more presses start nothing.
    /// </summary>
    [AvaloniaFact]
    public async Task TheBusyStateKeepsThePressedButtonInPlace()
    {
        foreach(var width in new double[] { WideWindow, NarrowWindow })
        {
            using(var host = new ReviewHost())
            {
                var model = host.Model;
                var view = new ReviewView { DataContext = model };
                var coverage = new List<Coverage> { Samples.Reviewed("src/Invoice.cs") };

                host.Review.Result = new FixedReviewResult(UnstagedResult(ReviewOutcome.Blocked, Blocking("src/Invoice.cs", 8), coverage)).Answer;

                using(var window = new ViewHost(view, width, 900))
                {
                    model.ShowRulesLine(new RulesOn(4, 3));
                    model.SelectedChoice = model.Choices[3];
                    window.Pump();

                    var head = view.FindControl<BusyButton>("StagedRunButton");

                    await AssertBusyInPlaceAsync(new BusyRun(host, window, view, head), PhysicalKey.Enter, 1);
                    Assert.Equal(VerdictKind.UnstagedFindings, model.Verdict.Kind);

                    var bar = view.FindControl<BusyButton>("RunButton");

                    await AssertBusyInPlaceAsync(new BusyRun(host, window, view, bar), PhysicalKey.Space, 2);
                    Assert.Equal(VerdictKind.UnstagedFindings, model.Verdict.Kind);
                }
            }
        }
    }

    /// <summary>
    /// "new" marks a file the unstaged review confirmed as added, on its line in the main list and in the panel, and is spoken with
    /// its name; a changed file has none. A staged review whose result names the same path as added marks nothing.
    /// </summary>
    [AvaloniaFact]
    public async Task TheNewNoteMarksOnlyAnAddedFileOfTheUnstagedReview()
    {
        using(var host = new ReviewHost())
        {
            var model = host.Model;
            var view = new ReviewView { DataContext = model };
            var coverage = new List<Coverage> { Samples.Reviewed("src/New.cs"), Samples.Reviewed("src/Ledger.cs") };
            var findings = Blocking("src/New.cs", 3);

            findings.AddRange(Blocking("src/Ledger.cs", 5));
            host.Review.Result = new FixedReviewResult(UnstagedResult(ReviewOutcome.Blocked, findings, coverage)).Answer;

            using(var window = new ViewHost(view, WideWindow, 900))
            {
                model.SelectedChoice = model.Choices[3];
                await host.RunAsync();
                window.Pump();

                Assert.Equal(2, model.FileGroups.Count);
                Assert.True(Group(model.FileGroups, "src/New.cs").IsNew);
                Assert.False(Group(model.FileGroups, "src/Ledger.cs").IsNew);
                Assert.StartsWith("src/Ledger.cs, 1 blocking", Group(model.FileGroups, "src/Ledger.cs").SpokenName, StringComparison.Ordinal);
                Assert.Equal(2, window.FindAll<TextBlock>(IsVisibleNewNote).Count);

                host.Review.Result = new FixedReviewResult(WithScope(UnstagedResult(ReviewOutcome.Blocked, findings, coverage), ScopeKind.Staged)).Answer;
                model.SelectedChoice = model.Choices[1];
                await model.RefreshAsync();
                await host.RunAsync();
                window.Pump();

                Assert.Equal(ScopeKind.Staged, host.Review.Scopes[1].Kind);
                Assert.Equal(2, model.FileGroups.Count);
                Assert.False(Group(model.FileGroups, "src/New.cs").IsNew);
                Assert.False(PanelFile(model.Panel.Files, "src/New.cs").IsNew);
                Assert.Empty(window.FindAll<TextBlock>(IsVisibleNewNote));
            }
        }
    }

    /// <summary>
    /// A run that ends after the choice moved away puts its banner, of the settings file or of a failure nobody expected, on its own
    /// kind: the page shown has none. Back on the unstaged changes the banner shows, with the state before the run.
    /// </summary>
    [AvaloniaFact]
    public async Task ALateBannerWaitsForItsOwnKind()
    {
        using(var host = new ReviewHost())
        {
            var model = host.Model;

            host.Review.Failure = new SettingsException("The value of severity must be block or warn.", 4, 17);
            model.SelectedChoice = model.Choices[3];
            await RunWhileTheChoiceMovesAsync(host, model.Choices[0]);

            Assert.Equal(ReviewKind.Push, model.ChosenKind);
            Assert.False(model.HasBanner);

            model.SelectedChoice = model.Choices[3];

            Assert.Equal("commitfence.json (in the working folder)(4,17): The value of severity must be block or warn.", model.BannerText);
            Assert.True(model.BannerOffersSettingsFile);
            Assert.Equal(VerdictKind.UnstagedReady, model.Verdict.Kind);
            Assert.Equal("Review now", model.Run.Text);

            host.Review.Failure = new InvalidOperationException("The disk went away.");
            await RunWhileTheChoiceMovesAsync(host, model.Choices[1]);

            Assert.Equal(ReviewKind.Staged, model.ChosenKind);
            Assert.False(model.HasBanner);

            model.SelectedChoice = model.Choices[3];

            Assert.StartsWith("The review failed unexpectedly.", model.BannerText, StringComparison.Ordinal);
            Assert.False(model.BannerOffersSettingsFile);
            Assert.Equal(VerdictKind.UnstagedReady, model.Verdict.Kind);
            Assert.Equal(2, host.Review.Scopes.Count);
        }
    }

    /// <summary>
    /// A banner of the push, the staged changes or a folder still clears when the choice moves away and back, as it did before the
    /// unstaged review; only the unstaged review keeps its own. A run of another kind that ends while the unstaged page shows its
    /// banner leaves that banner as it is.
    /// </summary>
    [AvaloniaFact]
    public async Task OnlyTheUnstagedReviewKeepsItsBanner()
    {
        using(var host = new ReviewHost())
        {
            var model = host.Model;

            host.Review.Failure = new SettingsException("The value of severity must be block or warn.", 4, 17);
            foreach(var index in new int[] { 0, 1, 2 })
            {
                model.SelectedChoice = model.Choices[index];
                await host.RunAsync();
                Assert.True(model.HasBanner);

                model.SelectedChoice = model.Choices[3];
                Assert.False(model.HasBanner);

                model.SelectedChoice = model.Choices[index];
                Assert.False(model.HasBanner);
                Assert.False(model.BannerOffersSettingsFile);
            }

            model.SelectedChoice = model.Choices[3];
            await host.RunAsync();
            var unstagedBanner = model.BannerText;

            model.SelectedChoice = model.Choices[2];
            host.Review.Failure = new InvalidOperationException("The disk went away.");
            await RunWhileTheChoiceMovesAsync(host, model.Choices[3]);

            Assert.Equal(ReviewKind.Unstaged, model.ChosenKind);
            Assert.Equal(unstagedBanner, model.BannerText);
            Assert.True(model.BannerOffersSettingsFile);

            model.SelectedChoice = model.Choices[2];
            Assert.False(model.HasBanner);

            model.SelectedChoice = model.Choices[3];
            Assert.Equal(unstagedBanner, model.BannerText);
        }
    }

    /// <summary>
    /// Starts a run of the kind chosen, holds the review back, moves the choice, then lets the review end.
    /// </summary>
    private static async Task RunWhileTheChoiceMovesAsync(ReviewHost host, ReviewChoiceViewModel moveTo)
    {
        using(var gate = new ManualResetEventSlim())
        {
            host.Review.Entered.Reset();
            host.Review.Gate = gate;
            var run = host.Model.RunCommand.ExecuteAsync(null);

            Assert.True(host.Review.Entered.Wait(TimeSpan.FromSeconds(60)));
            host.Model.SelectedChoice = moveTo;
            gate.Set();
            await run;
            host.Review.Gate = null;
        }
    }

    /// <summary>
    /// Presses the run button with a key while the review is held back, checks the busy state, presses again, then lets the review end.
    /// </summary>
    private static async Task AssertBusyInPlaceAsync(BusyRun busy, PhysicalKey key, int runs)
    {
        var model = busy.Host.Model;
        var place = PlaceOf(busy.Button, busy.View);
        var width = busy.Button.Bounds.Width;

        using(var gate = new ManualResetEventSlim())
        {
            busy.Host.Review.Entered.Reset();
            busy.Host.Review.Gate = gate;
            busy.View.FocusRunButton();
            Assert.True(busy.Window.HasFocusWithin(busy.Button));

            busy.Window.Press(key);
            Assert.True(busy.Host.Review.Entered.Wait(TimeSpan.FromSeconds(60)));
            busy.Window.Pump();

            Assert.True(model.IsBusy);
            Assert.True(busy.Button.IsEffectivelyVisible);
            Assert.True(busy.Button.IsBusy);
            Assert.Equal(place.X, PlaceOf(busy.Button, busy.View).X, 0.5);
            Assert.Equal(place.Y, PlaceOf(busy.Button, busy.View).Y, 0.5);
            Assert.Equal(width, busy.Button.Bounds.Width, 1);
            Assert.True(busy.Window.HasFocusWithin(busy.Button));
            Assert.Equal("Reviewing, busy", AutomationProperties.GetName(busy.Button));
            Assert.Equal("Reviewing", model.Verdict.Heading);
            Assert.Empty(model.Verdict.Facts);
            AssertWorkingBar(busy.Window);
            Assert.NotNull(busy.Window.Find<TextBlock>(new VisibleText("Reading unstaged changes, then checking them.").Matches));
            Assert.Null(busy.Window.Find<TextBlock>(new VisibleText("7 rules on: 4 block, 3 only warn").Matches));
            Assert.False(busy.View.FindControl<Panel>("EmptyBlock").IsEffectivelyVisible);
            foreach(var name in new string[] { "RunButton", "StagedRunButton", "BlockRunButton" })
            {
                var button = busy.View.FindControl<BusyButton>(name);

                Assert.Equal(ReferenceEquals(button, busy.Button), button.IsEffectivelyVisible);
            }

            busy.Window.Press(key);
            busy.Window.Press(PhysicalKey.Enter);
            model.Run.PressCommand.Execute(null);
            model.RunCommand.Execute(null);
            gate.Set();
            await Signals.Until(model, new RunsSettled(busy.Host.Review, model, runs).Holds);
            busy.Window.Pump();
            busy.Host.Review.Gate = null;
        }

        Assert.Equal(runs, busy.Host.Review.Scopes.Count);
        Assert.False(model.IsBusy);
        Assert.Empty(busy.Window.FindAll<ProgressTrack>(IsVisibleTrack));
    }

    /// <summary>
    /// The bar of a running review stands once on the page, 320 by 4, and says no fraction: its size is not known.
    /// </summary>
    private static void AssertWorkingBar(ViewHost window)
    {
        var bar = Assert.Single(window.FindAll<ProgressTrack>(IsVisibleTrack));

        Assert.Equal(320, bar.Bounds.Width, 0.5);
        Assert.Equal(4, bar.Bounds.Height, 0.5);
        Assert.True(bar.Fraction < 0);
    }

    private static bool IsVisibleTrack(ProgressTrack track)
    {
        return track.IsEffectivelyVisible;
    }

    /// <summary>
    /// The "new" note of a file's line, as the page shows it.
    /// </summary>
    private static bool IsVisibleNewNote(TextBlock block)
    {
        return block.IsEffectivelyVisible && block.Classes.Contains("newnote");
    }

    private static Point PlaceOf(Control control, Control within)
    {
        var at = control.TranslatePoint(new Point(0, 0), within);

        Assert.True(at.HasValue);

        return at.Value;
    }

    private static FileGroupViewModel Group(IReadOnlyList<FileGroupViewModel> groups, string path)
    {
        foreach(var group in groups)
        {
            if(string.CompareOrdinal(group.Path, path) == 0)
                return group;
        }

        throw new InvalidOperationException(path + " is not in the main list.");
    }

    /// <summary>
    /// The same result, said to be of another scope; the paths it records as added stay.
    /// </summary>
    private static ReviewResult WithScope(ReviewResult result, ScopeKind scope)
    {
        return new ReviewResult
        {
            Outcome = result.Outcome,
            Findings = result.Findings,
            Coverage = result.Coverage,
            Skipped = result.Skipped,
            Summary = result.Summary,
            Duration = result.Duration,
            Scope = scope,
            AddedPaths = result.AddedPaths
        };
    }

    /// <summary>
    /// Not a test of behaviour: the unstaged page before a run, busy from its head, after a blocking run, busy from the bar, after an
    /// empty run, and the bar with the folder chosen, at both widths, saved
    /// as pictures when the environment variable CF_SCREENSHOTS names a folder; skipped when it does not.
    /// </summary>
    [AvaloniaFact]
    public async Task TheUnstagedPageIsSavedAtBothWidthsWhenAFolderIsNamed()
    {
        var folder = Environment.GetEnvironmentVariable(ScreenshotVariable);

        if(string.IsNullOrWhiteSpace(folder))
            Assert.Skip(ScreenshotVariable + " names no folder.");

        foreach(var width in new double[] { WideWindow, NarrowWindow })
        {
            await SavePicturesAsync(Path.Combine(folder, "unstaged-review"), width);
        }
    }

    private static async Task SavePicturesAsync(string folder, double width)
    {
        var coverage = new List<Coverage>
        {
            Samples.Reviewed("src/Billing/Invoice.cs"),
            Samples.Reviewed("src/Billing/Refund.cs"),
            Samples.NotReviewed("src/Billing/Ledger.cs", "The file changed while it was read.")
        };
        var findings = Blocking("src/Billing/Refund.cs", 88);

        findings.AddRange(Blocking("src/Billing/Invoice.cs", 12));
        var blocked = UnstagedResult(ReviewOutcome.Blocked, findings, coverage);

        using(var host = new ReviewHost())
        {
            var model = host.Model;
            var view = new ReviewView { DataContext = model };
            var size = ((int)width).ToString(CultureInfo.InvariantCulture);

            using(var window = new ViewHost(new Window { Content = view, Width = width, Height = 900, RequestedThemeVariant = ThemeVariant.Dark }))
            {
                model.ShowRulesLine(new RulesOn(4, 3));
                model.SelectedChoice = model.Choices[3];
                window.Save(folder, $"pre-run-{size}.png");

                host.Review.Result = new FixedReviewResult(blocked).Answer;
                await SaveBusyAsync(new BusyRun(host, window, view, null), folder, $"busy-head-{size}.png");
                window.Save(folder, $"blocked-{size}.png");

                await SaveBusyAsync(new BusyRun(host, window, view, null), folder, $"busy-bar-{size}.png");

                host.Review.Result = new FixedReviewResult(UnstagedResult(ReviewOutcome.Clean, new List<Finding>(), new List<Coverage>())).Answer;
                await host.RunAsync();
                window.Save(folder, $"empty-{size}.png");

                model.SelectedChoice = model.Choices[2];
                window.Save(folder, $"folder-chosen-{size}.png");
            }
        }
    }

    /// <summary>
    /// Starts a run while the review is held back, saves the busy page, then lets the review end.
    /// </summary>
    private static async Task SaveBusyAsync(BusyRun busy, string folder, string name)
    {
        using(var gate = new ManualResetEventSlim())
        {
            busy.Host.Review.Entered.Reset();
            busy.Host.Review.Gate = gate;
            var run = busy.Host.Model.RunCommand.ExecuteAsync(null);

            Assert.True(busy.Host.Review.Entered.Wait(TimeSpan.FromSeconds(60)));
            busy.Window.Save(folder, name);
            gate.Set();
            await run;
            busy.Host.Review.Gate = null;
        }
    }

    /// <summary>
    /// Two panes: the choice on the bar's first line, beside the run button, each segment 180. One pane: the choice on the second line,
    /// as wide as the bar, four equal segments, no icons. In both the labels fit inside their segments and the choice inside the bar.
    /// </summary>
    private static void AssertBarLayout(ReviewView view, SegmentedList choice, bool twoPanes)
    {
        var bar = view.FindControl<Border>("Bar");
        var run = view.FindControl<Control>("RunButton");
        var first = choice.ContainerFromIndex(0).Bounds.Width;

        Assert.Equal(twoPanes ? 0 : 1, Grid.GetRow(choice));
        Assert.Equal(0, Grid.GetRow(run));
        for(var i = 0; i < 4; i++)
        {
            var segment = choice.ContainerFromIndex(i);

            if(twoPanes)
            {
                Assert.Equal(180, segment.Bounds.Width, 1);
            }
            else
            {
                Assert.Equal(first, segment.Bounds.Width, 1);
            }

            AssertLabelFits(segment);
        }

        Assert.True(Right(choice, bar) <= bar.Bounds.Width + 0.5);
        if(twoPanes)
            return;

        Assert.Equal(bar.Bounds.Width, choice.Bounds.Width, 1);
        foreach(var icons in choice.GetVisualDescendants())
        {
            if(icons is Panel panel && panel.Classes.Contains("segicons"))
                Assert.False(panel.IsVisible);
        }
    }

    private static void AssertLabelFits(Control segment)
    {
        foreach(var descendant in segment.GetVisualDescendants())
        {
            var label = descendant as TextBlock;

            if(label == null || !label.Classes.Contains("segment"))
                continue;

            label.Measure(Size.Infinity);
            var left = label.TranslatePoint(new Point(0, 0), segment);

            Assert.True(left.HasValue);
            Assert.True(left.Value.X >= 0);
            Assert.True(label.DesiredSize.Width <= label.Bounds.Width + 0.5);
            Assert.True(left.Value.X + label.Bounds.Width <= segment.Bounds.Width + 0.5);
        }
    }

    private static double Right(Control control, Control within)
    {
        var at = control.TranslatePoint(new Point(control.Bounds.Width, 0), within);

        return at.HasValue ? at.Value.X : double.MaxValue;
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

    private static PanelFileViewModel PanelFile(IReadOnlyList<PanelFileViewModel> files, string path)
    {
        foreach(var file in files)
        {
            if(string.CompareOrdinal(file.Path, path) == 0)
                return file;
        }

        throw new InvalidOperationException(path + " is not in the panel.");
    }

    private static List<Finding> Blocking(string file, int line)
    {
        return new List<Finding>
        {
            Samples.Finding(new FindingSample
            {
                File = file,
                Line = line,
                RuleId = "TEAM001",
                Severity = Severity.Block
            })
        };
    }

    /// <summary>
    /// A result of the unstaged review, with the files the discovery found added: the first covered file when there are findings.
    /// </summary>
    private static ReviewResult UnstagedResult(ReviewOutcome outcome, List<Finding> findings, List<Coverage> coverage)
    {
        var added = new HashSet<string>(StringComparer.Ordinal);

        if(findings.Count > 0)
            added.Add(coverage[0].What);

        return new ReviewResult
        {
            Outcome = outcome,
            Findings = findings,
            Coverage = coverage,
            Skipped = new List<string>(),
            Summary = string.Empty,
            Duration = TimeSpan.FromSeconds(0.8),
            Scope = ScopeKind.Unstaged,
            AddedPaths = added.ToFrozenSet(StringComparer.Ordinal)
        };
    }

    /// <summary>
    /// Counts the lookups of the index; the unstaged review must make none.
    /// </summary>
    private sealed class CountedStagedLookup
    {
        public int Count { get; private set; }

        public StagedAnswer Answer(string folder)
        {
            Count++;

            return new StagedAnswer { Staged = new string[] { "a.cs" }, HeadCommit = "4f2a91c" };
        }
    }

    /// <summary>
    /// A lookup of the push that waits for the test to let it go, and says when it has begun.
    /// </summary>
    private sealed class GatedPushLookup
    {
        private readonly ManualResetEventSlim _release;

        public GatedPushLookup(ManualResetEventSlim release)
        {
            _release = release;
        }

        public ManualResetEventSlim Entered { get; } = new ManualResetEventSlim();

        public PushScopeAnswer Answer(string folder)
        {
            Entered.Set();
            _release.Wait();

            return Samples.PushToOrigin();
        }
    }

    /// <summary>
    /// What a busy run is checked or pictured on: the host with its held-back review, the window, the view, and the button pressed.
    /// </summary>
    private sealed class BusyRun
    {
        public BusyRun(ReviewHost host, ViewHost window, ReviewView view, BusyButton button)
        {
            Host = host;
            Window = window;
            View = view;
            Button = button;
        }

        public ReviewHost Host { get; }

        public ViewHost Window { get; }

        public ReviewView View { get; }

        public BusyButton Button { get; }
    }

    /// <summary>
    /// A text the page shows, word for word.
    /// </summary>
    private sealed class VisibleText
    {
        private readonly string _text;

        public VisibleText(string text)
        {
            _text = text;
        }

        public bool Matches(TextBlock block)
        {
            return block.IsEffectivelyVisible && string.Equals(block.Text, _text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A text the page shows that contains these words.
    /// </summary>
    private sealed class VisibleTextContaining
    {
        private readonly string _part;

        public VisibleTextContaining(string part)
        {
            _part = part;
        }

        public bool Matches(TextBlock block)
        {
            return block.IsEffectivelyVisible && block.Text != null && block.Text.Contains(_part, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The condition a test waits for after a run it started with the keyboard: the review was asked so many times and the page is
    /// not busy any more.
    /// </summary>
    private sealed class RunsSettled
    {
        private readonly FakeReviewService _review;
        private readonly ReviewViewModel _model;
        private readonly int _runs;

        public RunsSettled(FakeReviewService review, ReviewViewModel model, int runs)
        {
            _review = review;
            _model = model;
            _runs = runs;
        }

        public bool Holds()
        {
            return _review.Scopes.Count == _runs && !_model.IsBusy && _model.HasResult;
        }
    }
}