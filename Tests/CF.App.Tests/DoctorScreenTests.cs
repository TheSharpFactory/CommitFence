using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using CF.App.Doctor;
using CF.App.Parts;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Doctor;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Services;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The Doctor screen: what it shows of the report the diagnosis gives (the verdict, the checks, the fix of a failing one, "This
/// machine"), what it does while the checks run, and the button of a fix that copies. A fake diagnosis answers.
/// </summary>
public sealed class DoctorScreenTests
{
    private readonly FakeDoctorService _doctor = new FakeDoctorService();
    private readonly FixedClock _clock = new FixedClock(Samples.Now);

    /// <summary>
    /// A hook that Lefthook manages has one "Check again" that asks again, shows the new result and keeps the keyboard on the button.
    /// </summary>
    [AvaloniaFact]
    public async Task LefthookHasOneCheckAgainAndRefreshesTheResult()
    {
        using(var shell = new ShellHost())
        {
            shell.Doctor.Answer = new HookSetupAnswer(managed: true, added: false).Answer;
            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                var doctor = shell.Model.Doctor;

                shell.Model.CurrentScreen = Screen.Doctor;
                await Signals.Until(doctor, new DoctorNotRunning(doctor).IsMet);
                host.Pump();

                var row = doctor.Groups[0].Checks[0];

                Assert.True(row.ShowsManualMark);
                Assert.True(doctor.IsLeftToYou);
                Assert.Equal("1 check is left to you", doctor.Heading);
                var opened = new List<string>();

                doctor.OpenFolderRequested += opened.Add;
                SingleActionLabeled(row.Actions, "Open the repository folder").OpenCommand.Execute(null);
                Assert.Equal(shell.RepositoryPath, Assert.Single(opened));
                var again = Assert.Single(host.FindAll<Button>(new VisibleControlNamed("Check again").Matches));

                Assert.Equal("CheckAgainButton", again.Name);
                shell.Doctor.Answer = new HookSetupAnswer(managed: false, added: true).Answer;
                Assert.True(again.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Enter);
                await Signals.Until(doctor, new DoctorNotRunning(doctor).IsMet);
                host.Pump();

                Assert.Equal(2, shell.Doctor.Folders.Count);
                Assert.True(doctor.Groups[0].Checks[0].ShowsPass);
                Assert.True(host.HasFocusWithin(host.Find<Button>(new ControlWithName("CheckAgainButton").Matches)));
            }
        }
    }

    /// <summary>
    /// A failing check is open with its fix, its lines and its two buttons, the passing ones are one line each, Tab reaches only
    /// those buttons, and "This machine" lists the facts of the report and says what is not known.
    /// </summary>
    [AvaloniaFact]
    public async Task FailingCheckIsOpenWithItsFixItsLinesAndItsButtons()
    {
        _doctor.Answer = new FixedDoctorReport(FakeDoctorService.Report(hookFails: true)).Answer;
        var model = Create(Samples.Folder("/work/invoicing"));

        using(var host = new ViewHost(new DoctorView { DataContext = model }, 1440, 900))
        {
            await model.ShownAsync();
            host.Pump();

            // the verdict, in the body's words, and what the screen's head says
            Assert.Equal("1 check fails", model.Heading);
            Assert.Equal("Until it is fixed, a push that sends a commit ends as Review incomplete and is refused.", SentenceOf(model));
            Assert.Equal("Whether this machine reviews the pushes of invoicing", model.Meta);
            Assert.Equal("3 checks", model.ChecksText);
            Assert.Equal($"Checked today, {Samples.Now.ToLocalTime():HH:mm}, in 1.3 s", model.CheckedText);
            var expectedGroups = new string[] { "Git and the hook", "C#" };

            Assert.Equal(expectedGroups, NamesOf(model.Groups));

            // only the failing check is open: its fix, the lines the body gives, the proposed move, and its two buttons; the others are one line
            var rows = ChecksOf(model.Groups);
            var open = SingleWithFix(rows);

            Assert.Equal("The pre-push hook runs CommitFence first", open.Title);
            var expectedNumbers = new int[] { 1, 2, 3, 4 };

            Assert.Equal(expectedNumbers, NumbersOf(open.Lines));
            var expectedFindingMarks = new bool[] { false, false, true, true };

            Assert.Equal(expectedFindingMarks, FindingMarksOf(open.Lines));
            var expectedMovedMarks = new bool[] { false, true, false, false };

            Assert.Equal(expectedMovedMarks, MovedMarksOf(open.AfterMoveLines));
            var expectedActions = new string[] { "Open the hook script", "Copy the hook line" };

            Assert.Equal(expectedActions, LabelsOf(open.Actions));
            Assert.Equal(2, host.FindAll<FileLines>(ShownControl.Matches).Count);

            // Tab reaches "Check again" and the two buttons of the fix, and nothing else
            var stops = AutomationNamesOf(host.FindAll<Button>(IsReachedByTab));

            var expectedStops = new string[] { "Check again", "Open the hook script", "Copy the hook line" };

            Assert.Equal(expectedStops, stops);

            // "This machine": the facts of the report, and what is not known says so
            var expectedMachineRows = new string[] { "Program", "Version", "Git", ".NET SDK", "Data" };

            Assert.Equal(expectedMachineRows, NamesOf(model.Machine));
            Assert.Equal("2.47.1.windows.1", model.Machine[2].Value);
            Assert.NotNull(host.Find<TextBlock>(new VisibleTextEqual("This machine").Matches));
            var withoutGitVersion = FakeDoctorService.Report(hookFails: true) with { Machine = FakeDoctorService.Report().Machine with { GitVersion = null } };

            _doctor.Answer = new FixedDoctorReport(withoutGitVersion).Answer;
            await model.CheckAsync();
            Assert.True(model.Machine[2].IsUnknown);
            Assert.Equal("Git: unknown", model.Machine[2].SpokenName);
        }
    }

    /// <summary>
    /// When every check passes the screen says it is ready for pushes and offers no button but "Check again".
    /// </summary>
    [AvaloniaFact]
    public async Task EveryCheckPassingIsReadyForPushesWithNoButtonButCheckAgain()
    {
        var model = Create(Samples.Folder("/work/invoicing"));

        using(var host = new ViewHost(new DoctorView { DataContext = model }, 1440, 900))
        {
            await model.ShownAsync();
            host.Pump();

            Assert.Equal(DoctorVerdictKind.Ready, model.Kind);
            Assert.Equal("Ready for pushes", model.Heading);
            Assert.Equal("Every check passes. A push from this machine is reviewed before it leaves.", SentenceOf(model));

            foreach(var row in ChecksOf(model.Groups))
            {
                Assert.False(row.HasFix);
            }

            var buttons = AutomationNamesOf(host.FindAll<Button>(ShownControl.Matches));

            var expectedButtons = new string[] { "Check again" };

            Assert.Equal(expectedButtons, buttons);
        }
    }

    /// <summary>
    /// While the checks run the screen hides the last results, disables "Check again" and drops a late report for another folder.
    /// </summary>
    [AvaloniaFact]
    public async Task CheckingHidesTheLastResultsDisablesCheckAgainAndDropsALateReportForAnotherFolder()
    {
        var other = new OpenedFolder
        {
            FolderPath = "/work/billing",
            SettingsPath = "/work/billing/commitfence.json",
            SettingsExist = false,
            Name = "billing",
            Branch = "main",
            InsideRepository = true
        };
        var held = new TaskCompletionSource();
        var entered = new TaskCompletionSource();
        var firstHeld = new TaskCompletionSource();

        _doctor.Answer = new HeldDoctorChecks(_doctor, firstHeld, held, entered).Answer;
        _doctor.StartedCount = 2;
        var model = Create(Samples.Folder("/work/invoicing"));

        using(var host = new ViewHost(new DoctorView { DataContext = model }, 1440, 900))
        {
            var first = model.ShownAsync();

            try
            {
                Assert.Equal("Checking", model.Heading);
                Assert.Equal("Checking whether this machine is ready for pushes.", SentenceOf(model));
                Assert.Null(model.CheckedText);
            }
            finally
            {
                firstHeld.SetResult();
            }

            // the first report, then "Check again": the old results and fix are hidden while the rows show their progress
            await first;
            host.Pump();
            Assert.Equal("1 check fails", model.Heading);
            Assert.True(model.AgainCommand.CanExecute(null));
            var again = model.CheckAsync();

            await entered.Task;
            host.Pump();
            Assert.Equal("Checking", model.Heading);
            Assert.Equal("3 checks: Git and the hook, C#.", SentenceOf(model));
            Assert.Equal($"Last checked today, {Samples.Now.ToLocalTime():HH:mm}", model.CheckedText);
            Assert.False(model.AgainCommand.CanExecute(null));
            Assert.False(host.Find<Button>(new ControlNamed("Check again").Matches).IsEffectivelyEnabled);
            var rows = ChecksOf(model.Groups);

            var expectedProgress = new string[] { "Finished", "Checking", "Waiting" };

            Assert.Equal(expectedProgress, ProgressTextsOf(rows));
            var expectedRings = new bool[] { false, true, false };

            Assert.Equal(expectedRings, RingsOf(rows));
            Assert.Contains("Finished", rows[0].SpokenName, StringComparison.Ordinal);

            foreach(var row in rows)
            {
                Assert.False(row.ShowsResult || row.HasFix);
            }

            Assert.Empty(host.FindAll<FileLines>(ShownControl.Matches));
            Assert.Single(host.FindAll<TextBlock>(new VisibleTextEqual("Waiting").Matches));

            // the screen moves to another repository while that check runs: its report arrives late and is dropped
            await model.ShowFolderAsync(other);
            host.Pump();
            Assert.Equal("2 checks fail", model.Heading);
            Assert.Equal("Whether this machine reviews the pushes of billing", model.Meta);
            held.SetResult();
            await again;
            host.Pump();
            Assert.Equal("2 checks fail", model.Heading);
            Assert.True(model.AgainCommand.CanExecute(null));
            var expectedFolders = new string[] { "/work/invoicing", "/work/invoicing", "/work/billing" };

            Assert.Equal(expectedFolders, _doctor.Folders);
        }
    }

    /// <summary>
    /// The button that copies the hook line puts the body's text on the clipboard and reads "Copied", and the button that opens the
    /// hook script asks the window to open the file at the line the body names.
    /// </summary>
    [AvaloniaFact]
    public async Task CopyTheHookLinePutsTheBodysTextOnTheClipboardAndReadsCopied()
    {
        _doctor.Answer = new FixedDoctorReport(FakeDoctorService.Report(hookFails: true)).Answer;
        var model = Create(Samples.Folder("/work/invoicing"));
        var clipboard = new FakeClipboard();

        using(var host = new ViewHost(new DoctorView { DataContext = model }, 1440, 900))
        {
            model.Clipboard = clipboard;
            await model.ShownAsync();
            host.Pump();

            var copy = SingleCopyAction(SingleWithFix(ChecksOf(model.Groups)).Actions).Copy;

            await copy.CopyCommand.ExecuteAsync(null);
            host.Pump();

            Assert.Equal(FakeDoctorService.HookLine, clipboard.Text);
            Assert.Equal("Copied", copy.SpokenName);
            Assert.NotNull(host.Find<TextBlock>(new VisibleTextEqual("Copied").Matches));
            copy.EndCopied();
            Assert.Equal("Copy the hook line", copy.SpokenName);

            // "Open the hook script" asks the window to open the file at the line the body names
            var asked = new FileOpenRequests();

            model.OpenFileRequested += asked.OnOpenFileRequested;
            SingleOpenAction(SingleWithFix(ChecksOf(model.Groups)).Actions).OpenCommand.Execute(null);
            Assert.Equal(new FileOpenRequest("/work/invoicing/.git/hooks/pre-push", 4), asked.Last);
        }
    }

    /// <summary>
    /// A reason that says the machine is not ready offers to open the Doctor, and a reason about a file does not.
    /// </summary>
    [AvaloniaFact]
    public async Task ReasonThatSaysTheMachineIsNotReadyOffersOpenDoctor()
    {
        using(var shell = new ShellHost())
        {
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Incomplete,
                Coverage = new Coverage[] { Samples.NotReviewed("Billing.csproj", "The machine is not ready: the .NET SDK is not installed (the dotnet command cannot be started), so the C# code cannot be judged."), Samples.NotReviewed("src/c.cs", "the file does not parse") }
            });

            shell.Review.Result = new FixedReviewResult(result).Answer;
            shell.Model.ShowReview();
            await shell.Model.Review.RunCommand.ExecuteAsync(null);

            // only the reason about the machine has the button, in its opened part
            var reasons = shell.Model.Review.Reasons.All;

            Assert.True(reasons[0].OpensDoctor);
            Assert.False(reasons[1].OpensDoctor);

            reasons[0].OpenDoctorCommand.Execute(null);
            Assert.Equal(Screen.Doctor, shell.Model.CurrentScreen);
        }
    }

    /// <summary>
    /// F5 while the checks run starts no second check, and the keyboard goes back to the fix or to "Check again" when the check ends.
    /// </summary>
    [AvaloniaFact]
    public async Task F5WhileChecksRunStartsNoSecondCheckAndRestoresTheKeyboardToTheFixOrCheckAgain()
    {
        using(var shell = new ShellHost())
        {
            shell.Doctor.Answer = new FixedDoctorReport(FakeDoctorService.Report(hookFails: true)).Answer;
            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                var model = shell.Model.Doctor;

                shell.Model.ShowDoctor();
                await Signals.Until(model, new DoctorFactsShown(model).IsMet);
                host.Pump();

                // F5 held down: the check that runs is the only one
                var held = new TaskCompletionSource();
                var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                shell.Doctor.Answer = new HeldDoctorReport(entered, held).Answer;
                var copy = host.Find<Button>(new ControlNamed("Copy the hook line").Matches);

                copy.Focus(NavigationMethod.Tab);
                try
                {
                    host.Press(PhysicalKey.F5);
                    await entered.Task.WaitAsync(TimeSpan.FromSeconds(60));
                    host.Press(PhysicalKey.F5);
                    host.Press(PhysicalKey.F5);

                    Assert.True(model.IsChecking);
                }
                finally
                {
                    var finished = Signals.Until(model, new DoctorNotChecking(model).IsMet);

                    held.SetResult();
                    await finished;
                }

                Assert.Equal(2, shell.Doctor.Folders.Count);
                host.Pump();
                var replacement = host.Find<Button>(new VisibleControlNamed("Copy the hook line").Matches);

                Assert.NotSame(copy, replacement);
                Assert.True(host.HasFocusWithin(replacement));

                // the fix the keyboard was in is gone: the keyboard is on "Check again"
                shell.Doctor.Answer = new FixedDoctorReport(FakeDoctorService.Report()).Answer;
                await model.CheckAsync();
                host.Pump();
                var checkAgain = host.Find<Button>(new ControlNamed("Check again").Matches);

                Assert.True(host.HasFocusWithin(checkAgain));

                // a fix that goes away while the keyboard is elsewhere leaves the keyboard where it is
                shell.Doctor.Answer = new FixedDoctorReport(FakeDoctorService.Report(hookFails: true)).Answer;
                await model.CheckAsync();
                host.Pump();
                shell.Doctor.Answer = new FixedDoctorReport(FakeDoctorService.Report()).Answer;
                var focus = host.Window.FocusManager;

                if(focus != null)
                    focus.Focus(null);

                await model.CheckAsync();
                host.Pump();
                Assert.False(host.HasFocusWithin(checkAgain));
            }
        }
    }

    private static bool IsReachedByTab(Button button)
    {
        return button.IsEffectivelyVisible && button.Focusable && button.IsTabStop;
    }

    private static string SentenceOf(DoctorViewModel model)
    {
        var sentence = string.Empty;

        foreach(var part in model.Sentence)
        {
            sentence += part.Text;
        }

        return sentence;
    }

    private static List<DoctorCheckViewModel> ChecksOf(IReadOnlyList<DoctorGroupViewModel> groups)
    {
        var checks = new List<DoctorCheckViewModel>();

        foreach(var group in groups)
        {
            checks.AddRange(group.Checks);
        }

        return checks;
    }

    private static DoctorCheckViewModel SingleWithFix(IReadOnlyList<DoctorCheckViewModel> checks)
    {
        var matches = new List<DoctorCheckViewModel>();

        foreach(var check in checks)
        {
            if(check.HasFix)
                matches.Add(check);
        }

        return Assert.Single(matches);
    }

    private static DoctorActionViewModel SingleActionLabeled(IReadOnlyList<DoctorActionViewModel> actions, string label)
    {
        var matches = new List<DoctorActionViewModel>();

        foreach(var action in actions)
        {
            if(string.CompareOrdinal(action.Label, label) == 0)
                matches.Add(action);
        }

        return Assert.Single(matches);
    }

    private static DoctorActionViewModel SingleCopyAction(IReadOnlyList<DoctorActionViewModel> actions)
    {
        var matches = new List<DoctorActionViewModel>();

        foreach(var action in actions)
        {
            if(action.IsCopy)
                matches.Add(action);
        }

        return Assert.Single(matches);
    }

    private static DoctorActionViewModel SingleOpenAction(IReadOnlyList<DoctorActionViewModel> actions)
    {
        var matches = new List<DoctorActionViewModel>();

        foreach(var action in actions)
        {
            if(action.IsOpen)
                matches.Add(action);
        }

        return Assert.Single(matches);
    }

    private static List<string> NamesOf(IReadOnlyList<DoctorGroupViewModel> groups)
    {
        var names = new List<string>();

        foreach(var group in groups)
        {
            names.Add(group.Name);
        }

        return names;
    }

    private static List<string> NamesOf(IReadOnlyList<MachineRowViewModel> rows)
    {
        var names = new List<string>();

        foreach(var row in rows)
        {
            names.Add(row.Name);
        }

        return names;
    }

    private static List<int> NumbersOf(IReadOnlyList<FileLineViewModel> lines)
    {
        var numbers = new List<int>();

        foreach(var line in lines)
        {
            numbers.Add(line.Number);
        }

        return numbers;
    }

    private static List<bool> FindingMarksOf(IReadOnlyList<FileLineViewModel> lines)
    {
        var marks = new List<bool>();

        foreach(var line in lines)
        {
            marks.Add(line.IsFinding);
        }

        return marks;
    }

    private static List<bool> MovedMarksOf(IReadOnlyList<FileLineViewModel> lines)
    {
        var marks = new List<bool>();

        foreach(var line in lines)
        {
            marks.Add(line.IsMoved);
        }

        return marks;
    }

    private static List<string> LabelsOf(IReadOnlyList<DoctorActionViewModel> actions)
    {
        var labels = new List<string>();

        foreach(var action in actions)
        {
            labels.Add(action.Label);
        }

        return labels;
    }

    private static List<string> ProgressTextsOf(IReadOnlyList<DoctorCheckViewModel> rows)
    {
        var texts = new List<string>();

        foreach(var row in rows)
        {
            texts.Add(row.ProgressText);
        }

        return texts;
    }

    private static List<bool> RingsOf(IReadOnlyList<DoctorCheckViewModel> rows)
    {
        var rings = new List<bool>();

        foreach(var row in rows)
        {
            rings.Add(row.ShowsRing);
        }

        return rings;
    }

    private static List<string> AutomationNamesOf(IReadOnlyList<Button> buttons)
    {
        var names = new List<string>();

        foreach(var button in buttons)
        {
            names.Add(AutomationProperties.GetName(button));
        }

        return names;
    }

    private DoctorViewModel Create(OpenedFolder folder)
    {
        return new DoctorViewModel(_doctor, _clock, folder);
    }
}