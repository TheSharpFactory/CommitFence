using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using CF.App.Parts;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Screens;
using CF.App.Tests.Support.Settings;
using CF.App.Tests.Support.Updates;
using CF.App.Updates;
using CF.Core.Updates;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The notice of a newer version in the app: the check once a day and when asked, Later, Update now with its progress, Cancel and the
/// restart, and the copy that cannot update itself. A fake updater answers; nothing is replaced and no network is used.
/// </summary>
public sealed class UpdateNoticeTests
{
    private static readonly NoticeStateCase[] _stateCases = new NoticeStateCase[]
    {
        new NoticeStateCase
        {
            Name = "Available",
            Title = "CommitFence 9.0.0.0 is available.",
            Line = "You have {installed}. Nothing is downloaded until you say so.",
            Bar = "none",
            Buttons = "Later, What's new, Update now"
        },
        new NoticeStateCase
        {
            Name = "CannotUpdate",
            Title = "CommitFence 9.0.0.0 is available.",
            Line = "You have {installed}. This copy is not a release download, so it cannot update itself.",
            Bar = "none",
            Buttons = "Later, Open the release page"
        },
        new NoticeStateCase
        {
            Name = "Downloading",
            Title = "Downloading 9.0.0.0",
            Line = "The app restarts when it is in place.",
            Bar = "64%",
            Buttons = "Cancel"
        },
        new NoticeStateCase
        {
            Name = "SizeNotKnown",
            Title = "Downloading 9.0.0.0",
            Line = "The app restarts when it is in place.",
            Bar = "moving",
            Buttons = "Cancel"
        },
        new NoticeStateCase
        {
            Name = "Cancelling",
            Title = "Cancelling the update",
            Line = "You will keep {installed}.",
            Bar = "none",
            Buttons = string.Empty
        },
        new NoticeStateCase
        {
            Name = "Replacing",
            Title = "Replacing the files with 9.0.0.0",
            Line = "Too late to cancel. It takes a moment.",
            Bar = "none",
            Buttons = string.Empty
        },
        new NoticeStateCase
        {
            Name = "Installed",
            Title = "9.0.0.0 is installed.",
            Line = "Restarting.",
            Bar = "none",
            Buttons = string.Empty
        },
        new NoticeStateCase
        {
            Name = "InstalledCouldNotRestart",
            Title = "9.0.0.0 is installed.",
            Line = "Close the app and start it again to use it.",
            Bar = "none",
            Buttons = "Close"
        },
        new NoticeStateCase
        {
            Name = "Cancelled",
            Title = "The update was cancelled.",
            Line = "You still have {installed}.",
            Bar = "none",
            Buttons = "Close"
        },
        new NoticeStateCase
        {
            Name = "Failed",
            Title = "The update failed.",
            Line = "The download is damaged. Nothing was changed. You still have {installed}.",
            Bar = "none",
            Buttons = "Close, Open the release page, Try again"
        }
    };

    private readonly FakeUpdater _updater = new FakeUpdater();
    private readonly MemoryCheckRecord _record = new MemoryCheckRecord();
    private readonly FixedClock _clock = new FixedClock(Samples.Now);
    private Task _running;

    /// <summary>
    /// The names of the states of the notice whose table of title, line, bar and buttons is checked.
    /// </summary>
    public static TheoryData<string> StateCaseNames { get; } = NamedCases.Names(_stateCases);

    /// <summary>
    /// An automatic check says nothing unless there is a newer version, a check that is asked for always says what it found, and a
    /// check that cannot reach GitHub counts as no check of the day.
    /// </summary>
    /// <param name="answer">What the fake updater answers: current, available or unavailable.</param>
    [AvaloniaTheory]
    [InlineData("current")]
    [InlineData("available")]
    [InlineData("unavailable")]
    public async Task NoticeDistinguishesManualAndAutomaticChecks(string answer)
    {
        if(answer == "available")
        {
            _updater.Result = FakeUpdater.Available("9.0.0.0", "The **best** version.\n\n### Fixes\n\n- One.\n\n### Downloads\n\n| a | b |");
        }
        else if(answer == "unavailable")
        {
            _updater.Result = new UpdateCheckResult { Status = UpdateCheckStatus.Failed, Problem = "GitHub could not be reached." };
        }

        var automatic = Create();

        await automatic.CheckAsync(false);

        var manual = Create();

        await manual.CheckAsync(true);

        if(answer == "current")
        {
            // nothing to say unless asked; and then it says the version
            Assert.False(automatic.IsNoticeVisible);
            Assert.Equal($"You have the latest version ({Samples.InstalledVersion}).", manual.StatusText);
            Assert.False(manual.CanUpdate);
            Assert.Equal(Samples.Now.UtcDateTime, _record.LastCheckUtc);

            // the automatic check follows the clock: once a day
            var later = Create();

            await later.CheckIfDueAsync();
            await later.CheckIfDueAsync();
            Assert.Equal(2, _updater.Checks);
            _clock.Now = Samples.Now.AddHours(23);
            await later.CheckIfDueAsync();
            Assert.Equal(2, _updater.Checks);
            _clock.Now = Samples.Now.AddHours(25);
            await later.CheckIfDueAsync();
            Assert.Equal(3, _updater.Checks);
        }
        else if(answer == "available")
        {
            // the same notice, asked or not: the version, the notes and the way to update
            foreach(var updates in new UpdatesViewModel[] { automatic, manual })
            {
                Assert.True(updates.IsNoticeVisible);
                Assert.Equal("CommitFence 9.0.0.0 is available.", updates.Title);
                Assert.Equal($"You have {Samples.InstalledVersion}. Nothing is downloaded until you say so.", updates.Line);
                Assert.True(updates.CanUpdate);
                Assert.True(updates.CanDismiss);
                Assert.True(updates.HasNotes);
                Assert.Equal("The best version.", updates.NotesLines[0].Text);
                Assert.Equal(3, updates.NotesLines.Count);
                Assert.Null(updates.StatusText);
            }
        }
        else
        {
            // no network is normal: the automatic check says nothing, the one asked for says why, and neither counts as the day's check
            Assert.False(automatic.IsNoticeVisible);
            Assert.Null(automatic.StatusText);
            Assert.StartsWith("Could not check for updates.", manual.StatusText, StringComparison.Ordinal);
            Assert.Contains("could not be reached", manual.StatusText, StringComparison.Ordinal);
            Assert.Null(_record.LastCheckUtc);
        }
    }

    /// <summary>
    /// Later hides the notice of the release it was pressed for: an automatic check does not bring that version back, a newer
    /// version does, and so does asking.
    /// </summary>
    [AvaloniaFact]
    public async Task LaterSuppressesOnlyTheDismissedRelease()
    {
        _updater.Result = FakeUpdater.Available("9.0.0.0");

        var updates = Create();

        await updates.CheckAsync(false);

        updates.DismissCommand.Execute(null);

        Assert.False(updates.IsNoticeVisible);

        // an automatic check does not bring the same version back
        await updates.CheckAsync(false);
        Assert.False(updates.IsNoticeVisible);

        // a newer one does
        _updater.Result = FakeUpdater.Available("9.1.0.0");
        await updates.CheckAsync(false);
        Assert.True(updates.IsNoticeVisible);

        // and so does asking
        updates.DismissCommand.Execute(null);
        await updates.CheckAsync(true);
        Assert.True(updates.IsNoticeVisible);
    }

    /// <summary>
    /// An installed update restarts the app with the folder it was started on and takes Cancel away, and an app that cannot start
    /// itself again says to close it and start it again, whenever the reports of the install are delivered.
    /// </summary>
    /// <param name="delivery">When the updater delivers the reports of the install.</param>
    [AvaloniaTheory]
    [InlineData(ProgressDelivery.Before)]
    [InlineData(ProgressDelivery.After)]
    [InlineData(ProgressDelivery.Never)]
    public async Task InstalledAppRestartsOrOffersManualRestart(ProgressDelivery delivery)
    {
        _updater.Delivery = delivery;
        _updater.Result = FakeUpdater.Available("9.0.0.0");

        var updates = Create();
        var restart = new RecordedRestart(true);

        updates.StartAndExit = restart.Start;
        await updates.CheckAsync(false);

        await updates.InstallAsync();
        _updater.DeliverHeld();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, _updater.Installs);
        Assert.NotNull(restart.Started);
        Assert.Equal("/work/repo", Assert.Single(restart.Started.ArgumentList));
        Assert.Equal(UpdateNoticeState.Installed, updates.NoticeState);
        Assert.Equal("9.0.0.0 is installed.", updates.Title);
        Assert.Equal("Restarting.", updates.Line);

        // the files were replaced: Cancel is gone
        Assert.True(updates.IsReplacing);
        Assert.False(updates.CanCancel);

        // an app that cannot start itself again says so, and stays usable
        var other = Create();

        _updater.Delivery = ProgressDelivery.Never;
        other.StartAndExit = new RecordedRestart(false).Start;
        await other.CheckAsync(false);
        await other.InstallAsync();
        Assert.Equal(UpdateNoticeState.InstalledCouldNotRestart, other.NoticeState);
        Assert.Equal("Close the app and start it again to use it.", other.Line);
        Assert.False(other.IsInstalling);
    }

    /// <summary>
    /// An install that was cancelled or that failed leaves the app usable and not restarted, and reports that reach the app after
    /// the install has ended change nothing that is shown.
    /// </summary>
    /// <param name="ending">How the install ends: cancelled or failed.</param>
    /// <param name="delivery">When the updater delivers the reports of the install.</param>
    [AvaloniaTheory]
    [InlineData("cancelled", ProgressDelivery.Before)]
    [InlineData("cancelled", ProgressDelivery.After)]
    [InlineData("cancelled", ProgressDelivery.Never)]
    [InlineData("failed", ProgressDelivery.Before)]
    [InlineData("failed", ProgressDelivery.After)]
    [InlineData("failed", ProgressDelivery.Never)]
    public async Task UnfinishedInstallKeepsAppUsable(string ending, ProgressDelivery delivery)
    {
        _updater.Delivery = delivery;
        _updater.Result = FakeUpdater.Available("9.0.0.0");

        var updates = Create();
        var restart = new RecordedRestart(true);

        updates.StartAndExit = restart.Start;
        await updates.CheckAsync(false);

        if(ending == "cancelled")
        {
            _updater.HoldInstall = new TaskCompletionSource();

            var install = updates.InstallAsync();

            await _updater.InstallStarted.Task;
            Dispatcher.UIThread.RunJobs();

            Assert.True(updates.CanCancel);
            Assert.False(updates.CanDismiss);

            updates.CancelUpdateCommand.Execute(null);
            await install;

            Assert.Equal(UpdateNoticeState.Cancelled, updates.NoticeState);
            Assert.Equal("The update was cancelled.", updates.Title);
            Assert.Equal($"You still have {Samples.InstalledVersion}.", updates.Line);
        }
        else
        {
            _updater.InstallFailure = new UpdateException("The download of version 9.0.0.0 is damaged. Nothing was changed.");

            await updates.InstallAsync();

            Assert.Equal(UpdateNoticeState.Failed, updates.NoticeState);
            Assert.Equal("The update failed.", updates.Title);
            Assert.Contains("damaged", updates.Line, StringComparison.Ordinal);
            Assert.EndsWith($" You still have {Samples.InstalledVersion}.", updates.Line, StringComparison.Ordinal);
        }

        // reports that were held back reach the app after the install has ended: they change nothing that is shown
        Dispatcher.UIThread.RunJobs();

        var shown = updates.NoticeState;
        var percent = updates.DownloadPercent;

        _updater.DeliverHeld();
        _updater.LastProgress.Report(new UpdateProgress { Stage = UpdateStage.Downloading, Percent = 90 });
        _updater.LastProgress.Report(new UpdateProgress { Stage = UpdateStage.Replacing });
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(shown, updates.NoticeState);
        Assert.Equal(percent, updates.DownloadPercent);
        Assert.False(updates.IsReplacing);

        Assert.Null(restart.Started);
        Assert.False(updates.IsInstalling);
        Assert.True(updates.IsIdle);
        Assert.True(updates.CanUpdate);
        Assert.True(updates.CanDismiss);
    }

    /// <summary>
    /// A copy that cannot update itself says why, offers the release page instead of Update now, downloads nothing, and opens the
    /// page of the release when asked.
    /// </summary>
    [AvaloniaFact]
    public async Task UnsupportedCopyOffersReleasePage()
    {
        _updater.Result = FakeUpdater.Available("9.0.0.0");
        _updater.Problem = "This copy is not a release download, so it cannot update itself.";

        var updates = Create();
        var browser = new RecordedOpenUri();

        updates.OpenUri = browser.Open;
        await updates.CheckAsync(false);

        Assert.False(updates.CanUpdate);
        Assert.True(updates.CanOpenReleasePage);
        Assert.True(updates.HasProblem);
        Assert.StartsWith("This copy is not a release download", updates.ProblemText, StringComparison.Ordinal);

        // nothing is downloaded
        await updates.InstallAsync();
        Assert.Equal(0, _updater.Installs);

        updates.OpenReleasePageCommand.Execute(null);
        Assert.NotNull(browser.Opened);
        Assert.Equal("https://github.com/TheSharpFactory/CommitFence/releases/tag/v9.0.0.0", browser.Opened.ToString());
    }

    /// <summary>
    /// In each state of the update the notice shows the title, the line, the bar and the buttons that its table gives for that
    /// state.
    /// </summary>
    /// <param name="caseName">The name of the state, which is the name of its case.</param>
    [AvaloniaTheory]
    [MemberData(nameof(StateCaseNames))]
    public async Task NoticeSaysWhatItsTableSaysForEachState(string caseName)
    {
        var stateCase = NamedCases.Find(_stateCases, caseName);
        var state = Enum.Parse<UpdateNoticeState>(stateCase.Name);
        var updates = Create();
        var labels = new List<string>();

        await Reach(updates, state);

        foreach(var button in updates.Buttons)
        {
            labels.Add(ButtonLabel(button));
        }

        // the title, the line, the bar (its percent, or a piece that moves, or none) and the buttons, as the table of the notice gives them
        Assert.Equal(state, updates.NoticeState);
        Assert.True(updates.IsNoticeVisible);
        Assert.Equal(stateCase.Title, updates.Title);
        Assert.Equal(stateCase.Line.Replace("{installed}", Samples.InstalledVersion, StringComparison.Ordinal), updates.Line);
        Assert.Equal(stateCase.Bar, updates.ShowsBar ? (updates.ShowsPercent ? updates.PercentText : "moving") : "none");
        Assert.Equal(stateCase.Buttons, string.Join(", ", labels));
        Assert.Equal(state == UpdateNoticeState.SizeNotKnown, updates.BarFraction < 0);
        await FinishRunning(updates);
    }

    /// <summary>
    /// The notice of a failed update shows Close, the release page and Try again as its main button, in that order, and Escape
    /// closes it.
    /// </summary>
    [AvaloniaFact]
    public async Task FailedNoticeMakesTryAgainItsMainActionAndEscapeClosesIt()
    {
        var updates = Create();

        await Reach(updates, UpdateNoticeState.Failed);

        using(var host = new ViewHost(new UpdateNoticeView { DataContext = updates }, 1440, 200))
        {
            var buttons = host.FindAll<Button>(ShownControl.Matches);

            Assert.Equal(3, buttons.Count);
            Assert.Contains("outlined", buttons[0].Classes);
            Assert.Contains("outlined", buttons[1].Classes);
            Assert.Equal("TryAgainButton", buttons[2].Name);
            Assert.Contains("main", buttons[2].Classes);

            Assert.True(buttons[2].Focus(NavigationMethod.Tab));
            host.Press(PhysicalKey.Escape);
            Assert.False(updates.IsNoticeVisible);
        }
    }

    /// <summary>
    /// F6 reaches the notice, What's new opens Settings with the keyboard on its update button and hides the notice there, the
    /// notice returns on the other screens, and Later sends the version away for good.
    /// </summary>
    [AvaloniaFact]
    public async Task WhatsNewFocusesUpdateNowInSettingsAndTheNoticeReturnsOnOtherScreens()
    {
        using(var shell = new ShellHost())
        {
            shell.Updater.Result = FakeUpdater.Available("9.0.0.0");

            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                await shell.Model.Updates.CheckAsync(false);
                host.Pump();

                var notice = host.Find<UpdateNoticeView>(AnyControl.Matches);

                Assert.True(notice.IsVisible);

                // F6 reaches the notice, after the rail and the screen's regions
                var reached = false;

                for(var i = 0; i < 6 && !reached; i++)
                {
                    host.Press(PhysicalKey.F6);
                    reached = host.HasFocusWithin(notice);
                }

                Assert.True(reached);

                // "What's new" opens Settings and shows the notes with the keyboard on its update button.
                var whatsNew = host.Find<Button>(new VisibleControlWithName("WhatsNewButton").Matches);

                Assert.True(whatsNew.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Enter);
                Assert.Equal(Screen.Settings, shell.Model.CurrentScreen);
                Assert.True(shell.Model.Settings.ShowsNotes);
                Assert.False(notice.IsEffectivelyVisible);

                var updateNow = Assert.Single(host.FindAll<Button>(new VisibleControlWithName("UpdateNowButton").Matches));

                Assert.Same(updateNow, FocusedElement.In(host));

                host.Press(PhysicalKey.Digit3, RawInputModifiers.Control);
                Assert.Equal(Screen.Dashboard, shell.Model.CurrentScreen);
                Assert.True(notice.IsEffectivelyVisible);

                var rail = host.Find<ListBox>(new ControlWithName("Rail").Matches);

                Assert.True(host.HasFocusWithin(rail));

                Assert.True(whatsNew.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Digit6, RawInputModifiers.Control);
                Assert.False(notice.IsEffectivelyVisible);
                Assert.True(host.HasFocusWithin(rail));

                host.Press(PhysicalKey.Digit3, RawInputModifiers.Control);
                Assert.True(notice.IsEffectivelyVisible);

                // "Later" sends the version away: the notice leaves, and the same version does not come back by itself
                host.Find<Button>(new VisibleControlWithName("LaterButton").Matches).Command.Execute(null);
                host.Pump();
                Assert.False(shell.Model.Updates.IsNoticeVisible);
                Assert.False(notice.IsVisible);
                await shell.Model.Updates.CheckAsync(false);
                host.Pump();
                Assert.False(notice.IsVisible);
            }
        }
    }

    /// <summary>
    /// The progress of a download does not restart the arrival of the notice, and a newer release found after an update was
    /// cancelled replaces the notice of the cancelled update.
    /// </summary>
    [AvaloniaFact]
    public async Task DownloadDoesNotRestartTheArrivalAndANewerReleaseReplacesAnOldOutcome()
    {
        var motion = Motion.Reduced;

        Motion.Reduced = new MotionPreference(false).IsReduced;

        try
        {
            using(var shell = new ShellHost())
            {
                shell.Updater.Result = FakeUpdater.Available("9.0.0.0");
                shell.Updater.HoldInstall = new TaskCompletionSource();

                using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
                {
                    var updates = shell.Model.Updates;

                    await updates.CheckAsync(false);
                    host.Pump();

                    var notice = host.Find<UpdateNoticeView>(AnyControl.Matches);

                    Assert.Equal(1, notice.Arrivals);

                    // every percent of a download raises the notice's properties: it stays as it is, with no new arrival
                    var install = updates.InstallAsync();

                    await shell.Updater.InstallStarted.Task;

                    foreach(var percent in new int[] { 10, 40, 70 })
                    {
                        shell.Updater.LastProgress.Report(new UpdateProgress { Stage = UpdateStage.Downloading, Percent = percent });
                        host.Pump();
                        Assert.Equal($"{percent}%", updates.PercentText);
                    }

                    Assert.Equal(1, notice.Arrivals);

                    // an update that was cancelled, still shown, gives way to the newer version found since
                    updates.CancelUpdateCommand.Execute(null);
                    await install;
                    Assert.Equal(UpdateNoticeState.Cancelled, updates.NoticeState);
                    shell.Updater.Result = FakeUpdater.Available("9.1.0.0");
                    await updates.CheckAsync(false);
                    Assert.Equal(UpdateNoticeState.Available, updates.NoticeState);
                    Assert.Equal("CommitFence 9.1.0.0 is available.", updates.Title);
                }
            }
        }
        finally
        {
            Motion.Reduced = motion;
        }
    }

    private static string ButtonLabel(UpdateButton button)
    {
        switch(button)
        {
            case UpdateButton.WhatsNew:
                return "What's new";
            case UpdateButton.OpenReleasePage:
                return "Open the release page";
            case UpdateButton.TryAgain:
                return "Try again";
            case UpdateButton.UpdateNow:
                return "Update now";
            case UpdateButton.Later:
                return "Later";
            case UpdateButton.Cancel:
                return "Cancel";
            case UpdateButton.Close:
                return "Close";
            default:
                throw new ArgumentOutOfRangeException(nameof(button));
        }
    }

    /// <summary>
    /// Brings the model to a state of the notice's table through the fake updater, the way the real one would.
    /// </summary>
    private async Task Reach(UpdatesViewModel updates, UpdateNoticeState state)
    {
        _updater.Result = FakeUpdater.Available("9.0.0.0");
        _updater.Delivery = ProgressDelivery.Before;
        _updater.Problem = state == UpdateNoticeState.CannotUpdate ? "This copy is not a release download, so it cannot update itself." : null;
        updates.StartAndExit = new RecordedRestart(state == UpdateNoticeState.Installed).Start;
        await updates.CheckAsync(false);

        switch(state)
        {
            case UpdateNoticeState.Available:
            case UpdateNoticeState.CannotUpdate:
                return;
            case UpdateNoticeState.Installed:
            case UpdateNoticeState.InstalledCouldNotRestart:
                await updates.InstallAsync();
                return;
            case UpdateNoticeState.Failed:
                _updater.InstallFailure = new UpdateException("The download is damaged. Nothing was changed.");
                await updates.InstallAsync();
                return;
        }

        // the states of an update that runs: it is held until the test lets it go
        _updater.HoldInstall = new TaskCompletionSource();
        _running = updates.InstallAsync();
        await _updater.InstallStarted.Task;
        Dispatcher.UIThread.RunJobs();

        if(state == UpdateNoticeState.Cancelled || state == UpdateNoticeState.Cancelling)
        {
            updates.CancelUpdateCommand.Execute(null);

            if(state == UpdateNoticeState.Cancelled)
            {
                await _running;
                _running = null;
            }

            return;
        }

        var report = state == UpdateNoticeState.Replacing ? new UpdateProgress { Stage = UpdateStage.Replacing } : new UpdateProgress { Stage = UpdateStage.Downloading, Percent = state == UpdateNoticeState.SizeNotKnown ? -1 : 64 };

        _updater.LastProgress.Report(report);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Lets a held update go, so that nothing is left running when the test ends.
    /// </summary>
    private async Task FinishRunning(UpdatesViewModel updates)
    {
        if(_running == null)
            return;

        updates.CancelUpdateCommand.Execute(null);

        if(_updater.HoldInstall != null)
            _updater.HoldInstall.TrySetResult();

        await _running;
        _running = null;
    }

    private UpdatesViewModel Create()
    {
        return new UpdatesViewModel(_updater, _record, _clock, "/work/repo");
    }
}