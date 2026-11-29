using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using CF.App.Parts;
using CF.App.Shell;
using CF.App.Tests.Support.Screens;
using CF.Core.Updates;
using Xunit;

namespace CF.App.Tests.Support;

/// <summary>
/// The pictures of the frame of the screens, empty and with a panel, and of the notice of a newer version: over the screen, as the
/// last row of the page under a screen, available, downloading and failed, in the sizes of the window.
/// </summary>
internal static class FramePictures
{
    public static async Task SaveAsync(ScreenshotSession session)
    {
        var shell = session.Shell;
        var window = session.Window;
        var host = session.Host;
        var folder = session.Folder;
        var theme = session.Theme;

        // an empty screen in the frame of the five screens: the head with the screen's name and an empty sheet, then with a panel
        // that the test gives it, at 1440 and at 760
        shell.Model.CurrentScreen = Screen.Dashboard;
        host.Pump();
        host.Save(folder, $"frame-empty-{theme}-1440.png");

        var frame = host.Find<ScreenFrame>(ShownControl.Matches);

        frame.Main = new TextBlock { Text = "The main column", Height = 400 };
        frame.Panel = new TextBlock { Text = "The panel", Height = 240 };
        host.Pump();
        host.Save(folder, $"frame-panel-{theme}-1440.png");
        window.Width = 760;
        window.Height = 1000;
        host.Pump();
        host.Save(folder, $"frame-panel-{theme}-760.png");
        frame.Panel = null;
        frame.Main = null;
        host.Pump();
        host.Save(folder, $"frame-empty-{theme}-760.png");
        window.Width = 1440;
        window.Height = 900;

        // the notice of a newer version, over the screen
        shell.Model.ShowRules();
        shell.Updater.Result = session.WaitingUpdate;
        await shell.Model.Updates.CheckAsync(true);
        Assert.True(shell.Model.Updates.CanUpdate);
        host.Save(folder, $"update-{theme}-1440x900.png");

        // the notice as the last row of the page under a screen: a version is available, an update downloads at 64 percent, it
        // failed; at 1440, at 760 by 1000, and at the window's smallest, 760 by 560, where every button must be in view
        shell.Model.CurrentScreen = Screen.Dashboard;
        host.Pump();
        host.Save(folder, $"notice-available-{theme}-1440.png");
        Assert.True(host.Find<Button>(new VisibleControlWithName("UpdateNowButton").Matches).Focus(NavigationMethod.Tab));
        host.Save(folder, $"notice-focus-{theme}-1440.png");
        host.ClearFocus();
        window.Width = 760;
        window.Height = 1000;
        host.Pump();
        host.Save(folder, $"notice-available-{theme}-760x1000.png");
        window.Width = 1440;
        window.Height = 900;
        shell.Updater.Delivery = ProgressDelivery.Before;
        shell.Updater.HoldInstall = new TaskCompletionSource();

        var install = shell.Model.Updates.InstallAsync();

        await shell.Updater.InstallStarted.Task;
        shell.Updater.LastProgress.Report(new UpdateProgress { Stage = UpdateStage.Downloading, Percent = 64 });
        host.Pump();
        Assert.Equal("64%", shell.Model.Updates.PercentText);
        host.Save(folder, $"notice-downloading-{theme}-1440.png");
        shell.Updater.InstallFailure = new UpdateException("The download does not match the signed list of checksums, so nothing was changed.");
        shell.Updater.HoldInstall.SetResult();
        await install;
        host.Pump();
        host.Save(folder, $"notice-failed-{theme}-1440.png");
        Assert.True(host.Find<Button>(new VisibleControlWithName("TryAgainButton").Matches).Focus(NavigationMethod.Tab));
        host.Save(folder, $"notice-failed-focus-{theme}-1440.png");
        host.ClearFocus();
        window.Width = 760;
        window.Height = 560;
        host.Pump();
        host.Save(folder, $"notice-failed-{theme}-760x560.png");
        window.Width = 1440;
        window.Height = 900;
    }
}