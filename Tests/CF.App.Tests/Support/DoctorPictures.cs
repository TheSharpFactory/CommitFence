using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using CF.App.Shell;
using CF.App.Tests.Support.Doctor;
using CF.App.Tests.Support.Screens;
using Xunit;

namespace CF.App.Tests.Support;

/// <summary>
/// The pictures of the Doctor screen: one check fails (at 1440, and the whole page at 760), the .NET SDK that global.json asks for is
/// missing, every check passes, and the checks run.
/// </summary>
internal static class DoctorPictures
{
    public static async Task SaveAsync(ScreenshotSession session)
    {
        var shell = session.Shell;
        var window = session.Window;
        var host = session.Host;
        var folder = session.Folder;
        var theme = session.Theme;

        // Doctor: one check fails (1440, and the whole page at 760), the .NET SDK that global.json asks for is missing, every check
        // passes, and the checks run (the notice is sent away first, so that it is not in these pictures)
        shell.Model.Updates.DismissCommand.Execute(null);
        shell.Doctor.Answer = new FixedDoctorReport(FakeDoctorService.Report(hookFails: true)).Answer;
        shell.Model.CurrentScreen = Screen.Doctor;
        await shell.Model.Doctor.CheckAsync();
        host.Pump();
        host.Save(folder, $"doctor-fail-{theme}-1440.png");

        var checkAgain = host.Find<Button>(new VisibleControlWithName("CheckAgainButton").Matches);

        Assert.True(checkAgain.Focus(NavigationMethod.Tab));
        host.Press(PhysicalKey.Tab);

        var openHook = host.Find<Button>(new VisibleControlNamed("Open the hook script").Matches);

        Assert.True(host.HasFocusWithin(openHook));
        host.Save(folder, $"doctor-focus-{theme}-1440.png");
        host.ClearFocus();
        window.Width = 760;
        window.Height = 1700;
        host.Pump();
        host.Save(folder, $"doctor-fail-{theme}-760.png");
        window.Width = 1440;
        window.Height = 900;
        shell.Doctor.Answer = new FixedDoctorReport(FakeDoctorService.SdkReport()).Answer;
        await shell.Model.Doctor.CheckAsync();
        host.ClearFocus();
        host.Pump();
        host.Save(folder, $"doctor-sdk-{theme}-1440.png");
        shell.Doctor.Answer = new FixedDoctorReport(FakeDoctorService.Report()).Answer;
        await shell.Model.Doctor.CheckAsync();
        host.ClearFocus();
        host.Pump();
        host.Save(folder, $"doctor-ready-{theme}-1440.png");
        shell.Doctor.Answer = new FixedDoctorReport(FakeDoctorService.Report(hookFails: true)).Answer;
        await shell.Model.Doctor.CheckAsync();

        using(var held = new ManualResetEventSlim())
        {
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            shell.Doctor.StartedCount = 2;
            shell.Doctor.Answer = new HeldDoctorCheck(entered, held).Answer;

            var checking = shell.Model.Doctor.CheckAsync();

            try
            {
                await entered.Task;
                host.Save(folder, $"doctor-checking-{theme}-1440.png");
            }
            finally
            {
                held.Set();
                await checking;
            }
        }
    }
}