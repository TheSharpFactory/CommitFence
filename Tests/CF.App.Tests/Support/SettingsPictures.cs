using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using CF.App.Parts;
using CF.App.Settings;
using CF.App.Shell;
using CF.App.Tests.Support.Screens;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Core.Updates;
using Xunit;

namespace CF.App.Tests.Support;

/// <summary>
/// The pictures of the Settings screen: up to date, the notes of the installed version, the choices of strictness with the way an
/// effect is edited and a save that is refused, a custom mapping in the file, and an update that is available, downloading and
/// failed.
/// </summary>
internal static class SettingsPictures
{
    public static async Task SaveAsync(ScreenshotSession session)
    {
        var shell = session.Shell;
        var window = session.Window;
        var host = session.Host;
        var folder = session.Folder;
        var theme = session.Theme;

        // Settings: up to date (1440 and 760), the notes of the version installed shown, a custom mapping in the file, then an update
        // that is available, downloading and failed (1440, and the whole page at 760)
        shell.Updater.Delivery = ProgressDelivery.Before;
        shell.Updater.InstallFailure = null;
        shell.Updater.HoldInstall = null;
        shell.Updater.Result = FakeUpdater.UpToDate();
        shell.Model.CurrentScreen = Screen.Settings;
        await shell.Model.Updates.CheckAsync(true);
        await shell.Model.Settings.RefreshAsync();
        host.ClearFocus();
        host.Pump();
        host.Save(folder, $"settings-{theme}-1440.png");

        var strictness = host.Find<SegmentedList>(new VisibleControlWithName("StrictnessChoice").Matches);

        Assert.True(strictness.ContainerFromIndex(strictness.SelectedIndex).Focus(NavigationMethod.Tab));
        host.Pump();
        host.Save(folder, $"settings-focus-{theme}-1440.png");
        host.ClearFocus();
        window.Width = 760;
        window.Height = 1300;
        host.Pump();
        host.Save(folder, $"settings-{theme}-760.png");
        window.Width = 1440;
        window.Height = 900;
        shell.Model.Settings.ShowsNotes = true;
        window.Height = 1300;
        host.Pump();
        host.Save(folder, $"settings-notes-{theme}-1440.png");
        shell.Model.Settings.ShowsNotes = false;
        window.Height = 900;
        await SaveStrictnessAsync(session);
        shell.SettingsService.Custom = new Strictness(StrictnessPreset.Custom, null, Severity.Block, Severity.Warn);
        await shell.Model.Settings.RefreshAsync();
        host.Pump();
        host.Save(folder, $"settings-custom-{theme}-1440.png");
        shell.SettingsService.Custom = null;
        await shell.Model.Settings.RefreshAsync();
        shell.Updater.Result = session.WaitingUpdate;
        await shell.Model.Updates.CheckAsync(true);
        host.Pump();
        host.Save(folder, $"settings-available-{theme}-1440.png");
        window.Width = 760;
        window.Height = 1500;
        host.Pump();
        host.Save(folder, $"settings-available-{theme}-760.png");
        window.Width = 1440;
        window.Height = 900;
        shell.Updater.HoldInstall = new TaskCompletionSource();

        var installs = shell.Updater.Installs;
        var settingsInstall = shell.Model.Updates.InstallAsync();

        while(shell.Updater.Installs == installs)
        {
            await Task.Delay(5);
        }

        await Task.Delay(20);
        shell.Updater.LastProgress.Report(new UpdateProgress { Stage = UpdateStage.Downloading, Percent = 64 });
        host.Pump();
        host.Save(folder, $"settings-downloading-{theme}-1440.png");
        window.Width = 760;
        window.Height = 1500;
        host.Pump();
        host.Save(folder, $"settings-downloading-{theme}-760.png");
        window.Width = 1440;
        window.Height = 900;
        shell.Updater.InstallFailure = new UpdateException("The download does not match the signed list of checksums, so nothing was changed.");
        shell.Updater.HoldInstall.SetResult();
        await settingsInstall;
        host.Pump();
        host.Save(folder, $"settings-failed-{theme}-1440.png");
        Assert.True(host.Find<Button>(new VisibleControlWithName("TryUpdateAgainButton").Matches).Focus(NavigationMethod.Tab));
        host.Pump();
        host.Save(folder, $"settings-failed-focus-{theme}-1440.png");
        host.ClearFocus();
        window.Width = 760;
        window.Height = 1500;
        host.Pump();
        host.Save(folder, $"settings-failed-{theme}-760.png");
        window.Width = 1440;
        window.Height = 900;
    }

    private static async Task SaveStrictnessAsync(ScreenshotSession session)
    {
        var shell = session.Shell;
        var host = session.Host;
        var folder = session.Folder;
        var theme = session.Theme;
        var settings = shell.Model.Settings;

        host.Save(folder, $"settings-preset-{theme}-1440.png");
        settings.SelectedChoice = settings.Choices[3];
        await settings.ChoiceSettledAsync();
        host.Save(folder, $"settings-own-{theme}-1440.png");

        shell.SettingsService.SaveFailure = new RuleChangeException("Could not write commitfence.json: the file is read-only.");
        settings.EffectEditors[1].Choose(Severity.Block);
        await settings.ChoiceSettledAsync();
        host.Save(folder, $"settings-refused-{theme}-1440.png");

        shell.SettingsService.SaveFailure = null;
        settings.RetryStrictnessCommand.Execute(null);
        await settings.ChoiceSettledAsync();

        foreach(var width in new int[] { 1440, 900 })
        {
            host.Window.Width = width;
            host.Pump();

            var warning = host.Find<EffectPickerButton>(new VisibleControlNamed("warning effect").Matches);

            Assert.True(warning.Focus(NavigationMethod.Tab));
            host.Press(PhysicalKey.Enter);
            host.Save(folder, $"settings-editing-{theme}-{width}.png");
            host.Press(PhysicalKey.Escape);
        }

        host.Window.Width = 1440;
        host.ClearFocus();
        settings.SelectedChoice = settings.Choices[1];
        await settings.ChoiceSettledAsync();
        host.Save(folder, $"settings-replaced-{theme}-1440.png");
        await settings.ShownAsync();
    }
}