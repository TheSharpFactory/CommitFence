using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CF.App.Parts;
using CF.App.Settings;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Screens;
using CF.App.Tests.Support.Settings;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Core.Updates;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The Settings screen: the strictness choice and its table, the update status row in each of its states, the notes of the version,
/// and the way the notice's "What's new" lands here. A fake settings service, updater and languages answer.
/// </summary>
public sealed class SettingsScreenTests
{
    private static readonly string[] _presetLabels = new string[] { "Quiet", "Standard", "Strict", "Your own" };
    private static readonly string[] _standardLabel = new string[] { "Standard" };
    private static readonly string[] _strictLabel = new string[] { "Strict" };
    private static readonly UpdateStatusButton[] _updateNowButton = new UpdateStatusButton[] { UpdateStatusButton.UpdateNow };
    private static readonly string[] _noteHeadings = new string[] { "The app, 2 notes", "Fixes, 1 note" };
    private static readonly string[] _markedNotes = new string[] { "Intro.", "The app", "**Rules** one.", "Two.", "Fixes", "One `code`." };
    private static readonly bool[] _headingLines = new bool[] { false, true, false, false, true, false };
    private static readonly bool[] _itemLines = new bool[] { false, false, true, true, false, true };

    private Task _running;

    private static string Notes { get; } = "Intro.\n\n### The app\n\n- **Rules** one.\n- Two.\n\n### Fixes\n\n- One `code`.\n\n### Downloads\n\n| a | b |";

    /// <summary>Moving focus between presets leaves settings untouched until a choice is activated.</summary>
    [AvaloniaFact]
    public async Task MovingThroughPresetsDoesNotWriteUntilTheChoiceIsActivated()
    {
        using(var shell = new ShellHost())
        {
            var model = shell.Model.Settings;

            using(var host = new ViewHost(new SettingsView { DataContext = model }, 1440, 900))
            {
                await model.RefreshAsync();
                host.Pump();

                Assert.Equal(_presetLabels, ChoiceLabels(model.Choices));
                Assert.NotNull(model.SelectedChoice);
                Assert.Equal("Standard", model.SelectedChoice.Label);
                Assert.Equal(_standardLabel, CurrentChoiceLabels(model.Choices));
                Assert.StartsWith("Your own would start as Standard, shown in grey.", model.PresetNote, StringComparison.Ordinal);
                Assert.StartsWith("With Standard, the words of the file mark **41** rules as block, **26** rules as warn and **11** rules as off.", model.Sentence, StringComparison.Ordinal);
                Assert.Equal("Files ending in .cs: 502 in invoicing. A full review judges them with the reference assemblies of the repository's .NET SDK.", Assert.Single(model.LanguageCards).Detail);
                Assert.Equal("Each language comes as a plug-in. This version has one.", model.LanguagesNote);

                var segments = host.Find<SegmentedList>(IsStrictnessChoice);

                Assert.True(segments.ContainerFromIndex(1).Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.ArrowRight);

                Assert.True(host.HasFocusWithin(segments.ContainerFromIndex(2)));
                Assert.Empty(shell.SettingsService.Saved);
                Assert.NotNull(model.SelectedChoice);
                Assert.Equal("Standard", model.SelectedChoice.Label);

                host.Press(PhysicalKey.Enter);
                await model.ChoiceSettledAsync();

                Assert.Equal(new List<StrictnessPreset> { StrictnessPreset.Strict }, shell.SettingsService.Saved);
                Assert.Equal(_strictLabel, CurrentChoiceLabels(model.Choices));
                Assert.True(model.Rows[1].Cells[2].IsInForce);
                Assert.StartsWith("Your own would start as Strict, shown in grey.", model.PresetNote, StringComparison.Ordinal);
                Assert.StartsWith("With Strict, the words of the file mark **47** rules as block, **20** rules as warn and **11** rules as off.", model.Sentence, StringComparison.Ordinal);

                host.Press(PhysicalKey.ArrowLeft);
                host.Press(PhysicalKey.ArrowLeft);
                host.Press(PhysicalKey.Space);
                await model.ChoiceSettledAsync();

                Assert.Equal(new List<StrictnessPreset> { StrictnessPreset.Strict, StrictnessPreset.Quiet }, shell.SettingsService.Saved);
                Assert.StartsWith("Your own would start as Quiet, shown in grey.", model.PresetNote, StringComparison.Ordinal);

                shell.SettingsService.SaveFailure = new RuleChangeException("The file could not be written.");
                host.Press(PhysicalKey.ArrowRight);
                host.Press(PhysicalKey.Enter);
                await model.ChoiceSettledAsync();

                Assert.NotNull(model.SelectedChoice);
                Assert.Equal("Quiet", model.SelectedChoice.Label);
                Assert.True(host.HasFocusWithin(segments.ContainerFromIndex(1)));
                Assert.Equal("The file could not be written.", model.WriteFailure);
            }
        }
    }

    /// <summary>Undo restores the custom mapping across presets and refuses to overwrite an outside edit.</summary>
    [AvaloniaFact]
    public async Task UndoRestoresTheOwnMappingAcrossPresetsAndRefusesAnOutsideChange()
    {
        using(var shell = new ShellHost())
        {
            var original = new Strictness(StrictnessPreset.Custom, Severity.Block, Severity.Block, null);

            shell.SettingsService.Custom = original;
            var model = shell.Model.Settings;

            await model.RefreshAsync();

            await ChoosePreset(model, StrictnessPreset.Standard);

            Assert.True(model.HasUndo);
            await ChoosePreset(model, StrictnessPreset.Quiet);

            Assert.Equal("Quiet replaced your own, in which warning blocked.", model.UndoText);
            model.UndoCommand.Execute(null);
            await model.ChoiceSettledAsync();

            Assert.Equal(original, shell.SettingsService.Custom);
            Assert.NotNull(model.SelectedChoice);
            Assert.Equal("Your own", model.SelectedChoice.Label);
            Assert.Equal("Blocks", model.EffectEditors[1].Cell.Word);
            Assert.False(model.HasUndo);

            await ChoosePreset(model, StrictnessPreset.Quiet);
            shell.SettingsService.OutsideEdit();
            await ChoosePreset(model, StrictnessPreset.Standard);
            model.UndoCommand.Execute(null);
            await model.ChoiceSettledAsync();

            Assert.Equal(Strictness.Standard, shell.SettingsService.Show(shell.RepositoryPath).Current);
            Assert.Equal("Could not undo: commitfence.json changed on disk.", model.WriteFailure);
            Assert.NotNull(model.SelectedChoice);
            Assert.Equal("Standard", model.SelectedChoice.Label);
            Assert.True(model.HasUndo);
            await model.ShownAsync();

            Assert.False(model.HasUndo);
        }
    }

    /// <summary>A refused effect write restores the value and announces the failure while keeping focus on the editor.</summary>
    [AvaloniaFact]
    public async Task RefusedEffectWriteRestoresTheValueAndAnnouncesWithoutMovingFocus()
    {
        using(var shell = new ShellHost())
        {
            var model = shell.Model.Settings;

            using(var host = new ViewHost(new SettingsView { DataContext = model }, 1440, 900))
            {
                await model.RefreshAsync();
                await ChoosePreset(model, StrictnessPreset.Custom);
                host.Pump();
                shell.SettingsService.SaveFailure = new RuleChangeException("Could not write commitfence.json: the file is read-only.");
                var trigger = host.Find<EffectPickerButton>(IsWarningEffect);

                Assert.True(trigger.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Enter);

                Assert.False(host.HasFocusWithin(trigger));
                host.Press(PhysicalKey.ArrowUp);
                host.Press(PhysicalKey.Enter);
                await model.ChoiceSettledAsync();
                host.Pump();

                Assert.Equal("Warns", Assert.IsType<IValueProvider>(ControlAutomationPeer.CreatePeerForElement(trigger), exactMatch: false).Value);
                Assert.Equal("Could not write commitfence.json: the file is read-only.", model.WriteFailure);
                Assert.Equal("Your change was not kept: warning still warns.", model.FailureDetail);
                Assert.True(host.HasFocusWithin(trigger));
                var live = host.Find<Border>(IsStrictnessAnnouncement);

                Assert.Equal(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(live));
                Assert.Contains("Could not write commitfence.json", AutomationProperties.GetName(live), StringComparison.Ordinal);

                var editor = new EffectPicker { DataContext = model.EffectEditors[1], Width = 124, VerticalAlignment = VerticalAlignment.Bottom };

                using(var shortHost = new ViewHost(new Panel { Children = { editor } }, 320, 200))
                {
                    Assert.True(shortHost.Find<EffectPickerButton>(AcceptEffectPickerButton).Focus(NavigationMethod.Tab));
                    shortHost.Press(PhysicalKey.Space);
                    var picker = shortHost.Find<Border>(IsVisiblePickerSurface);
                    var top = picker.TranslatePoint(default, shortHost.Window);
                    var anchor = editor.TranslatePoint(default, shortHost.Window);

                    Assert.NotNull(top);
                    Assert.NotNull(anchor);
                    Assert.InRange(top.Value.X, 0, shortHost.Window.Bounds.Width - picker.Bounds.Width);
                    Assert.InRange(top.Value.Y, 0, anchor.Value.Y - picker.Bounds.Height);
                    shortHost.Press(PhysicalKey.Escape);

                    Assert.True(shortHost.HasFocusWithin(editor));
                }
            }
        }
    }

    /// <summary>Try again repeats a refused edit against the current mapping.</summary>
    [AvaloniaFact]
    public async Task TryAgainRepeatsTheRefusedEditAgainstTheCurrentMapping()
    {
        using(var shell = new ShellHost())
        {
            var model = shell.Model.Settings;

            using(var host = new ViewHost(new SettingsView { DataContext = model }, 1440, 900))
            {
                await model.RefreshAsync();
                await ChoosePreset(model, StrictnessPreset.Custom);
                host.Pump();

                var choice = host.Find<SegmentedList>(IsStrictnessChoice);

                var selection = Assert.IsType<ISelectionProvider>(ControlAutomationPeer.CreatePeerForElement(choice), exactMatch: false);

                Assert.False(selection.CanSelectMultiple);
                Assert.Equal("Your own", Assert.Single(selection.GetSelection()).GetName());
                var chosen = choice.ContainerFromIndex(3);
                var chosenOrigin = chosen.TranslatePoint(default, choice).Value;

                Assert.InRange(chosenOrigin.X + chosen.Bounds.Width, 0, choice.Bounds.Width);

                shell.SettingsService.SaveFailure = new RuleChangeException("The file is read-only.");
                model.EffectEditors[1].Choose(Severity.Block);
                await model.ChoiceSettledAsync();
                host.Pump();
                var retry = host.Find<Button>(new VisibleControlNamed("Try again").Matches);

                shell.SettingsService.SaveFailure = new RuleChangeException("Another program is writing the file.");
                Assert.True(retry.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Enter);
                await model.ChoiceSettledAsync();

                Assert.Equal("Another program is writing the file.", model.WriteFailure);

                shell.SettingsService.SaveFailure = null;
                shell.SettingsService.Custom = shell.SettingsService.Custom with { Suggestion = null };
                host.Press(PhysicalKey.Enter);
                await model.ChoiceSettledAsync();

                Assert.False(model.HasWriteFailure);
                Assert.Equal(Severity.Block, shell.SettingsService.Custom.Warning);
                Assert.Null(shell.SettingsService.Custom.Suggestion);
                var live = host.Find<Border>(IsStrictnessAnnouncement);

                Assert.Equal("warning blocks. Saved at once.", AutomationProperties.GetName(live));
            }
        }
    }

    private static async Task ChoosePreset(SettingsViewModel model, StrictnessPreset preset)
    {
        var matches = new List<StrictnessChoiceViewModel>();

        foreach(var choice in model.Choices)
        {
            if(choice.Preset == preset)
                matches.Add(choice);
        }

        model.SelectedChoice = Assert.Single(matches);
        await model.ChoiceSettledAsync();
    }

    /// <summary>Choosing Strict and then immediately Standard leaves Standard in the file.</summary>
    [AvaloniaFact]
    public async Task ChoosingStrictAndAtOnceStandardAgainLeavesStandardInTheFile()
    {
        using(var shell = new ShellHost())
        {
            var model = shell.Model.Settings;

            await model.RefreshAsync();

            // the second choice is made while the first save is still in flight: the saves run in order and the last choice is the one kept
            using(var gate = new ManualResetEventSlim(false))
            {
                shell.SettingsService.SaveGate = gate;
                model.SelectedChoice = model.Choices[2];
                model.SelectedChoice = model.Choices[1];
                gate.Set();
                await model.ChoiceSettledAsync();

                Assert.Equal(new List<StrictnessPreset> { StrictnessPreset.Strict, StrictnessPreset.Standard }, shell.SettingsService.Saved);
                Assert.NotNull(model.SelectedChoice);
                Assert.Equal("Standard", model.SelectedChoice.Label);
                Assert.Equal(_standardLabel, CurrentChoiceLabels(model.Choices));
                Assert.StartsWith("With Standard, ", model.Sentence, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>Each update status state shows the text, controls and indicators defined for it.</summary>
    /// <param name="stateName">The update status state.</param>
    /// <param name="words">The expected spoken status text.</param>
    /// <param name="buttons">The expected button labels, in order.</param>
    [AvaloniaTheory]
    [InlineData("UpToDate", "Up to date. Checked today, {time}.", "Check now")]
    [InlineData("LastChecked", "Last checked today, {time}.", "Check now")]
    [InlineData("NeverChecked", "Not checked yet.", "Check now")]
    [InlineData("Checking", "Checking for updates", "")]
    [InlineData("CouldNotCheck", "Could not check for updates. GitHub could not be reached.", "Try again")]
    [InlineData("Available", "9.0.0.0 is available. You have {installed}.", "Update now")]
    [InlineData("CannotUpdate", "9.0.0.0 is available. You have {installed}. This copy is not a release download, so it cannot update itself.", "Open the release page")]
    [InlineData("Downloading", "Downloading 9.0.0.0 64%", "Cancel")]
    [InlineData("SizeNotKnown", "Downloading 9.0.0.0", "Cancel")]
    [InlineData("Cancelling", "Cancelling the update", "")]
    [InlineData("Replacing", "Replacing the files with 9.0.0.0 Too late to cancel.", "")]
    [InlineData("Installed", "9.0.0.0 is installed. Restarting.", "")]
    [InlineData("InstalledCouldNotRestart", "9.0.0.0 is installed. Close the app and start it again to use it.", "")]
    [InlineData("Cancelled", "The update was cancelled. You still have {installed}.", "Check now")]
    [InlineData("Failed", "The update failed. The download is damaged. Nothing was changed. You still have {installed}. Try again, or download it from the release page.", "Open the release page, Try again")]
    public async Task StatusRowSaysWhatItsTableSaysForEachStateWithItsButtons(string stateName, string words, string buttons)
    {
        var kind = Enum.Parse<UpdateStatusKind>(stateName);

        using(var shell = new ShellHost())
        {
            var status = shell.Model.Settings.Status;

            await Reach(shell, kind);

            Assert.Equal(kind, status.Kind);
            Assert.Equal(words.Replace("{time}", Samples.Now.ToLocalTime().ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{installed}", Samples.InstalledVersion, StringComparison.Ordinal), status.SpokenText);
            Assert.Equal(buttons, string.Join(", ", ButtonLabels(status.Buttons)));
            Assert.Equal(kind == UpdateStatusKind.Downloading || kind == UpdateStatusKind.SizeNotKnown, status.ShowsBar);
            Assert.Equal(kind == UpdateStatusKind.SizeNotKnown, status.BarFraction < 0);

            // the status leads the page in one pane for every state but the quiet ones
            Assert.Equal(kind != UpdateStatusKind.UpToDate && kind != UpdateStatusKind.LastChecked && kind != UpdateStatusKind.NeverChecked && kind != UpdateStatusKind.Checking, status.LeadsOnePane);
            Assert.Equal(kind == UpdateStatusKind.UpToDate || kind == UpdateStatusKind.Installed || kind == UpdateStatusKind.InstalledCouldNotRestart, status.ShowsTick);
            await Finish(shell);
        }
    }

    /// <summary>A requested check answers in the status row without a notice, and opening "What's new" shows the notes in Settings.</summary>
    [AvaloniaFact]
    public async Task ACheckAskedForAnswersInTheStatusRowAndTheNoticeStaysHiddenAndWhatsNewLandsWithTheNotesShown()
    {
        using(var shell = new ShellHost())
        {
            shell.Record.LastCheckUtc = Samples.Now.UtcDateTime.AddHours(-3);
            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                var status = shell.Model.Settings.Status;
                var wait = new SettingsUpdateWait(shell, host);

                // a check of an earlier run claims nothing: no tick, and "Check now"
                Assert.Equal(UpdateStatusKind.LastChecked, status.Kind);
                Assert.StartsWith("Last checked today, ", status.Rest, StringComparison.Ordinal);
                Assert.False(status.ShowsTick);

                // F5 on Settings is "Check now": it answers "Up to date" here, and the notice does not appear
                shell.Model.CurrentScreen = Screen.Settings;
                host.Pump();
                host.Press(PhysicalKey.F5);
                await WaitUntil(host, wait.CheckFinished);

                Assert.Equal(UpdateStatusKind.UpToDate, status.Kind);
                Assert.Equal($"Up to date. Checked today, {Samples.Now.ToLocalTime():HH:mm}.", status.Rest);
                Assert.False(shell.Model.Updates.IsNoticeVisible);

                // a check that could not finish says so here, with its reason, and the notice stays away
                shell.Updater.Result = new UpdateCheckResult { Status = UpdateCheckStatus.Failed, Problem = "GitHub could not be reached." };
                await status.CheckNowCommand.ExecuteAsync(null);

                Assert.Equal(UpdateStatusKind.CouldNotCheck, status.Kind);
                Assert.Equal("GitHub could not be reached.", status.Meta);
                Assert.False(shell.Model.Updates.IsNoticeVisible);

                // a newer version found by the automatic check shows the notice; "What's new" opens Settings with the notes shown and the keyboard on "Update now"
                shell.Updater.Result = FakeUpdater.Available("9.0.0.0", Notes);
                shell.Model.CurrentScreen = Screen.Dashboard;
                await shell.Model.Updates.CheckAsync(false);
                host.Pump();

                Assert.True(shell.Model.Updates.IsNoticeVisible);

                // a check asked for that fails while the update is known: the row keeps its words and its button and says so under them
                shell.Updater.Result = new UpdateCheckResult { Status = UpdateCheckStatus.Failed, Problem = "GitHub could not be reached." };
                await status.CheckNowCommand.ExecuteAsync(null);

                Assert.Equal(UpdateStatusKind.Available, status.Kind);
                Assert.Equal($"9.0.0.0 is available. You have {Samples.InstalledVersion}.", status.Lead + " " + status.Rest);
                Assert.Equal("Could not check for updates. GitHub could not be reached.", status.Meta);
                Assert.Equal(_updateNowButton, status.Buttons);
                shell.Updater.Result = FakeUpdater.Available("9.0.0.0", Notes);
                await shell.Model.Updates.CheckAsync(false);

                Assert.Equal(string.Empty, status.Meta);
                host.Find<Button>(IsVisibleWhatsNewButton).Command.Execute(null);
                await WaitUntil(host, wait.NotesAndUpdateButtonAreReady);

                Assert.Equal(Screen.Settings, shell.Model.CurrentScreen);
                Assert.True(shell.Model.Settings.ShowsNotes);
                Assert.True(shell.Model.Updates.IsNoticeVisible);
                Assert.True(host.HasFocusWithin(host.Find<Button>(SettingsUpdateWait.IsVisibleUpdateButton)));

                // Ctrl+U is "Update now" while it shows
                shell.Model.Updates.StartAndExit = RestartRefused;
                shell.Updater.Delivery = ProgressDelivery.Never;
                shell.Updater.HoldInstall = new TaskCompletionSource();
                host.Press(PhysicalKey.U, RawInputModifiers.Control);
                await shell.Updater.InstallStarted.Task;
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(UpdateStatusKind.Downloading, status.Kind);
                shell.Updater.HoldInstall.SetResult();
                await WaitUntil(host, wait.UpdateIsIdle);
            }
        }
    }

    /// <summary>Folded release notes show headings and counts, and expanded notes show all their items.</summary>
    [AvaloniaFact]
    public async Task NotesFoldedGiveTheirHeadingsWithCountsAndShownGiveTheItems()
    {
        using(var shell = new ShellHost())
        {
            var notes = shell.Model.Settings.Notes;

            // the version installed: its heading, folded
            Assert.Equal($"What's in {shell.Services.ProductInfo.Version}", notes.Heading);
            Assert.StartsWith("Released ", notes.Released, StringComparison.Ordinal);
            Assert.True(notes.HasNotes);
            Assert.True(notes.ShowsFolded);

            // a version that waits: its headings with how many notes stand under each, and no date (the release gives none)
            shell.Updater.Result = FakeUpdater.Available("9.0.0.0", Notes);
            await shell.Model.Updates.CheckAsync(false);

            Assert.Equal("What's new in 9.0.0.0", notes.Heading);
            Assert.Equal(string.Empty, notes.Released);
            Assert.Equal(_noteHeadings, SpokenHeadings(notes.Headings));
            Assert.True(notes.ShowsFolded);

            // shown: the paragraph, each heading and the items with their bold and code marks, up to the downloads
            notes.ShowTheNotesCommand.Execute(null);

            Assert.True(notes.ShowsWhole);
            AssertExpandedLines(notes.Lines);
            Assert.True(notes.CanOpenReleasePage);
            notes.HideTheNotesCommand.Execute(null);

            Assert.True(notes.ShowsFolded);

            // notes longer than the notice's limit are shown whole, so the items shown agree with the folded counts
            var longList = LongNotes();

            shell.Updater.Result = FakeUpdater.Available("9.1.0.0", "### Everything\n\n" + longList);
            await shell.Model.Updates.CheckAsync(false);
            notes.ShowTheNotesCommand.Execute(null);

            Assert.Equal("Everything, 60 notes", Assert.Single(notes.Headings).SpokenName);
            Assert.Equal(60, CountItems(notes.Lines));
        }
    }

    /// <summary>One-pane Settings leads with a pending update and saves the motion switch on this machine.</summary>
    [AvaloniaFact]
    public async Task OnePaneLeadsWithTheStatusWhileAnUpdateWaitsAndTheSwitchOfMotionIsKeptOnThisMachine()
    {
        using(var shell = new ShellHost())
        {
            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 760, Height = 1000 }))
            {
                shell.Model.CurrentScreen = Screen.Settings;
                await WaitUntil(host, new SettingsLanguageWait(shell.Model.Settings).HasLanguageCards);
                var view = host.Find<SettingsView>(AcceptSettingsView);
                var repository = SingleDescendant<StackPanel>(view, "RepositoryColumn");
                var app = SingleDescendant<Grid>(view, "AppColumn");
                var columns = SingleDescendant<Grid>(view, "Columns");

                // up to date: this repository first, this app 48 under it
                Assert.Equal(new Controls { repository, app }, columns.Children);
                Assert.Equal("AppHead", ((Control)app.Children[0]).Name);

                // an update waits: this app comes first, and its status row leads it
                shell.Updater.Result = FakeUpdater.Available("9.0.0.0");
                await shell.Model.Updates.CheckAsync(false);
                host.Pump();

                Assert.Equal(new Controls { app, repository }, columns.Children);
                Assert.Equal("StatusRow", ((Control)app.Children[0]).Name);
                Assert.True(view.IsEffectivelyVisible);

                // two columns from 1304 wide, in the order of the page
                host.Window.Width = 1440;
                host.Pump();

                Assert.Equal(new Controls { repository, app }, columns.Children);

                // on a system with no setting of its own the row of motion is the switch, saved at once on this machine and followed by the app
                var motion = Motion.ReducedOnThisMachine;

                try
                {
                    var model = new SettingsViewModel(new SettingsParts
                    {
                        Services = shell.Services,
                        Folder = Samples.Folder(shell.RepositoryPath),
                        Updates = shell.Model.Updates,
                        InstallFolder = Samples.InstallFolder,
                        FollowsSystemMotion = false
                    });
                    var row = MotionRow(model.Facts);

                    Assert.True(row.HasSwitch);
                    Assert.Equal("Reduce motion", row.Value);
                    row.IsOn = true;
                    Assert.True(shell.Machine.ReduceMotion);
                    Assert.True(Motion.ReducedOnThisMachine);
                }
                finally
                {
                    Motion.ReducedOnThisMachine = motion;
                }
            }
        }
    }

    /// <summary>The motion row explains the current Windows setting and how to change it.</summary>
    /// <param name="reduced">Whether Windows reduces motion.</param>
    /// <param name="value">The expected text describing the current setting.</param>
    /// <param name="instructions">The expected instructions for changing the setting.</param>
    [AvaloniaTheory]
    [InlineData(false, "Follows Windows: animations are on.", "Turn them off in Windows Settings, Accessibility, Visual effects.")]
    [InlineData(true, "Follows Windows: animations are off.", "Turn them on in Windows Settings, Accessibility, Visual effects.")]
    public void WindowsMotionExplainsHowToChangeTheCurrentSetting(bool reduced, string value, string instructions)
    {
        using(var shell = new ShellHost())
        {
            var previous = Motion.Reduced;

            try
            {
                Motion.Reduced = new MotionPreference(reduced).IsReduced;
                var model = new SettingsViewModel(new SettingsParts
                {
                    Services = shell.Services,
                    Folder = Samples.Folder(shell.RepositoryPath),
                    Updates = shell.Model.Updates,
                    InstallFolder = Samples.InstallFolder,
                    FollowsSystemMotion = true
                });
                var row = MotionRow(model.Facts);

                Assert.Equal(value, row.Value);
                Assert.Equal(instructions, row.Second);
            }
            finally
            {
                Motion.Reduced = previous;
            }
        }
    }

    private static bool IsStrictnessChoice(SegmentedList list)
    {
        return string.CompareOrdinal(list.Name, "StrictnessChoice") == 0;
    }

    private static bool IsWarningEffect(EffectPickerButton button)
    {
        return string.CompareOrdinal(AutomationProperties.GetName(button), "warning effect") == 0;
    }

    private static bool IsStrictnessAnnouncement(Border border)
    {
        return string.CompareOrdinal(border.Name, "StrictnessAnnouncement") == 0;
    }

    private static bool AcceptEffectPickerButton(EffectPickerButton button)
    {
        return true;
    }

    private static bool IsVisiblePickerSurface(Border border)
    {
        return string.CompareOrdinal(border.Name, "PickerSurface") == 0 && border.IsEffectivelyVisible;
    }

    private static bool IsVisibleWhatsNewButton(Button button)
    {
        return string.CompareOrdinal(button.Name, "WhatsNewButton") == 0 && button.IsEffectivelyVisible;
    }

    private static bool AcceptSettingsView(SettingsView view)
    {
        return true;
    }

    private static bool RestartRefused(ProcessStartInfo startInfo)
    {
        return false;
    }

    private static bool RestartSucceeded(ProcessStartInfo startInfo)
    {
        return true;
    }

    private static List<string> ChoiceLabels(IReadOnlyList<StrictnessChoiceViewModel> choices)
    {
        var labels = new List<string>(choices.Count);

        foreach(var choice in choices)
        {
            labels.Add(choice.Label);
        }

        return labels;
    }

    private static List<string> CurrentChoiceLabels(IReadOnlyList<StrictnessChoiceViewModel> choices)
    {
        var labels = new List<string>();

        foreach(var choice in choices)
        {
            if(choice.IsCurrent)
                labels.Add(choice.Label);
        }

        return labels;
    }

    private static List<string> ButtonLabels(IReadOnlyList<UpdateStatusButton> buttons)
    {
        var labels = new List<string>(buttons.Count);

        foreach(var button in buttons)
        {
            labels.Add(ButtonLabel(button));
        }

        return labels;
    }

    private static List<string> SpokenHeadings(IReadOnlyList<NoteHeadingViewModel> headings)
    {
        var spoken = new List<string>(headings.Count);

        foreach(var heading in headings)
        {
            spoken.Add(heading.SpokenName);
        }

        return spoken;
    }

    private static void AssertExpandedLines(IReadOnlyList<NoteLineViewModel> lines)
    {
        var marked = new List<string>(lines.Count);
        var headings = new List<bool>(lines.Count);
        var items = new List<bool>(lines.Count);

        foreach(var line in lines)
        {
            marked.Add(line.Marked);
            headings.Add(line.IsHeading);
            items.Add(line.IsItem);
        }

        Assert.Equal(_markedNotes, marked);
        Assert.Equal(_headingLines, headings);
        Assert.Equal(_itemLines, items);
    }

    private static string LongNotes()
    {
        var lines = new List<string>(60);

        for(var i = 1; i <= 60; i++)
        {
            lines.Add($"- Note number {i} says something that fills the line.");
        }

        return string.Join("\n", lines);
    }

    private static int CountItems(IReadOnlyList<NoteLineViewModel> lines)
    {
        var count = 0;

        foreach(var line in lines)
        {
            if(line.IsItem)
                count++;
        }

        return count;
    }

    private static T SingleDescendant<T>(SettingsView view, string name)
        where T : Control
    {
        var matches = new List<T>();

        foreach(var descendant in view.GetVisualDescendants())
        {
            if(descendant is T control && string.CompareOrdinal(control.Name, name) == 0)
                matches.Add(control);
        }

        return Assert.Single(matches);
    }

    private static FactRowViewModel MotionRow(IReadOnlyList<FactRowViewModel> facts)
    {
        var matches = new List<FactRowViewModel>();

        foreach(var fact in facts)
        {
            if(string.CompareOrdinal(fact.Name, "Motion") == 0)
                matches.Add(fact);
        }

        return Assert.Single(matches);
    }

    private static async Task WaitUntil(ViewHost host, Func<bool> condition)
    {
        for(var i = 0; i < 200 && !condition(); i++)
        {
            host.Pump();
            await Task.Delay(5);
        }

        Assert.True(condition());
        host.Pump();
    }

    private static string ButtonLabel(UpdateStatusButton button)
    {
        switch(button)
        {
            case UpdateStatusButton.CheckNow:
                return "Check now";
            case UpdateStatusButton.TryCheckAgain:
                return "Try again";
            case UpdateStatusButton.UpdateNow:
                return "Update now";
            case UpdateStatusButton.Cancel:
                return "Cancel";
            case UpdateStatusButton.OpenReleasePage:
                return "Open the release page";
            case UpdateStatusButton.TryUpdateAgain:
                return "Try again";
            default:
                throw new ArgumentOutOfRangeException(nameof(button));
        }
    }

    /// <summary>
    /// Brings the model to a state of the status row through the fake updater, the way the real one would.
    /// </summary>
    private async Task Reach(ShellHost shell, UpdateStatusKind kind)
    {
        var updates = shell.Model.Updates;
        var updater = shell.Updater;

        updater.Result = FakeUpdater.Available("9.0.0.0");
        updater.Delivery = ProgressDelivery.Before;
        updater.Problem = kind == UpdateStatusKind.CannotUpdate ? "This copy is not a release download, so it cannot update itself." : null;
        updates.StartAndExit = kind == UpdateStatusKind.Installed ? RestartSucceeded : RestartRefused;
        shell.Record.LastCheckUtc = kind == UpdateStatusKind.NeverChecked ? null : Samples.Now.UtcDateTime;
        switch(kind)
        {
            case UpdateStatusKind.LastChecked:
            case UpdateStatusKind.NeverChecked:
                return;
            case UpdateStatusKind.UpToDate:
                updater.Result = FakeUpdater.UpToDate();
                await updates.CheckAsync(true);
                updates.StatusText = null;
                return;
            case UpdateStatusKind.Checking:
                updater.HoldCheck = new TaskCompletionSource();
                _running = updates.CheckAsync(true);
                return;
            case UpdateStatusKind.CouldNotCheck:
                updater.Result = new UpdateCheckResult { Status = UpdateCheckStatus.Failed, Problem = "GitHub could not be reached." };
                await updates.CheckAsync(true);
                return;
        }

        await updates.CheckAsync(false);
        switch(kind)
        {
            case UpdateStatusKind.Available:
            case UpdateStatusKind.CannotUpdate:
                return;
            case UpdateStatusKind.Installed:
            case UpdateStatusKind.InstalledCouldNotRestart:
                await updates.InstallAsync();
                return;
            case UpdateStatusKind.Failed:
                updater.InstallFailure = new UpdateException("The download is damaged. Nothing was changed.");
                await updates.InstallAsync();
                return;
        }

        // the states of an update that runs: it is held until the test lets it go
        updater.HoldInstall = new TaskCompletionSource();
        _running = updates.InstallAsync();
        await updater.InstallStarted.Task;
        Dispatcher.UIThread.RunJobs();
        if(kind == UpdateStatusKind.Cancelled || kind == UpdateStatusKind.Cancelling)
        {
            updates.CancelUpdateCommand.Execute(null);
            if(kind == UpdateStatusKind.Cancelled)
            {
                await _running;
                _running = null;
            }

            return;
        }

        var report = kind == UpdateStatusKind.Replacing ? new UpdateProgress { Stage = UpdateStage.Replacing } : new UpdateProgress { Stage = UpdateStage.Downloading, Percent = kind == UpdateStatusKind.SizeNotKnown ? -1 : 64 };

        updater.LastProgress.Report(report);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Lets go of what a state was held on, so that nothing is left running.
    /// </summary>
    private async Task Finish(ShellHost shell)
    {
        var check = shell.Updater.HoldCheck;

        if(check != null)
            check.TrySetResult();

        var install = shell.Updater.HoldInstall;

        if(install != null)
            install.TrySetResult();

        if(_running != null)
            await _running;
    }
}