using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using CF.App.Parts;
using CF.App.Shell;
using CF.App.Tests.Support.Doctor;
using CF.App.Tests.Support.Screens;
using CF.App.Tests.Support.Setup;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Setup;
using Xunit;

namespace CF.App.Tests.Support;

/// <summary>
/// The pictures of the setup of CommitFence in a folder: the Rules screen before the settings are written, a start that fails in
/// three ways, a start that is running, the file written, and Doctor adding the line to a hook, failing to, and adding it.
/// </summary>
internal static class SetupPictures
{
    public static async Task SaveAsync(ScreenshotSession session)
    {
        var host = session.Host;
        var folder = session.Folder;
        var theme = session.Theme;
        var setup = new FakeSetupService { WorktreeRoot = OperatingSystem.IsWindows() ? "C:/Projects/invoicing" : "/home/dev/projects/invoicing" };
        var setupFileRules = new List<FileRule>(session.FileRules);

        setupFileRules[0] = RulesHost.FileRule(new FileRuleSample
        {
            Id = "IDE0055",
            Title = "Fix formatting",
            State = FileRuleState.On,
            Severity = Severity.Block,
            Line = 14
        });

        using(var shell = new ShellHost(new ShellHostParts
        {
            Settings = null,
            FileRules = setupFileRules,
            Setup = setup
        }))
        {
            shell.Clock.Now = new DateTimeOffset(new DateTime(2026, 11, 24, 10, 42, 0, DateTimeKind.Local));
            session.Window.DataContext = shell.Model;
            host.ClearFocus();
            await Signals.FileRulesArrived(shell.Model.Rules);
            host.Pump();
            Assert.Single(host.FindAll<Button>(new MainButtonNamed("Start CommitFence here").Matches));
            host.Save(folder, $"rules-start-{theme}-1440.png");

            var rules = shell.Model.Rules;
            var failedStart = Failure("Could not write commitfence.json: the folder is read-only.",
                "Nothing was written. Make the folder writable and try again, or copy the three lines and create the file yourself.");

            setup.Start = new FixedSetupStart(failedStart).Report;
            await rules.Setup.StartSettingsCommand.ExecuteAsync(null);
            host.Save(folder, $"rules-startfail-{theme}-1440.png");

            setup.Start = new FixedSetupStart(Failure("Could not write commitfence.json: a folder named commitfence.json already exists there.",
                "Nothing was written. Move or rename the commitfence.json folder, then try again.")).Report;
            await rules.Setup.StartSettingsCommand.ExecuteAsync(null);
            host.Save(folder, $"rules-startfail-folder-{theme}-1440.png");

            setup.Start = new FixedSetupStart(Failure("Could not write commitfence.json: the folder is not in a Git repository.",
                "Nothing was written. Open a Git repository, then try again.")).Report;
            await rules.Setup.StartSettingsCommand.ExecuteAsync(null);
            host.Save(folder, $"rules-startfail-no-repository-{theme}-1440.png");

            using(var startHeld = new ManualResetEventSlim())
            {
                var startEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                setup.Start = new HeldSetupStart(startEntered, startHeld, failedStart).Report;

                var starting = rules.Setup.StartSettingsCommand.ExecuteAsync(null);

                try
                {
                    await startEntered.Task;
                    host.Save(folder, $"rules-starting-{theme}-1440.png");
                }
                finally
                {
                    startHeld.Set();
                    await starting;
                }

                setup.Start = null;
                await rules.Setup.StartSettingsCommand.ExecuteAsync(null);
                host.Pump();
                host.ClearFocus();
                host.Save(folder, $"rules-started-{theme}-1440.png");

                var checkedAt = new DateTimeOffset(new DateTime(2026, 11, 24, 17, 12, 0, DateTimeKind.Local));
                var hook = new HookPictureScenario(checkedAt, setup.WorktreeRoot);

                shell.Clock.Now = checkedAt;
                shell.Doctor.Answer = hook.Report;
                shell.Model.CurrentScreen = Screen.Doctor;
                await Signals.Until(shell.Model.Doctor, new DoctorNotRunning(shell.Model.Doctor).IsMet);
                host.Pump();
                host.Save(folder, $"doctor-add-{theme}-1440.png");

                var checkAgain = host.Find<Button>(new VisibleControlWithName("CheckAgainButton").Matches);

                Assert.True(checkAgain.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Tab);

                var add = host.Find<Button>(new VisibleControlNamed("Add the line to .husky/pre-push, as line 2").Matches);

                Assert.True(host.HasFocusWithin(add));
                host.Save(folder, $"doctor-addfocus-{theme}-1440.png");

                var row = shell.Model.Doctor.Groups[0].Checks[0];

                using(var addHeld = new ManualResetEventSlim())
                {
                    var addEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    var readOnly = Failure("Could not write .husky/pre-push: the file is read-only.",
                        "Nothing was changed. Make it writable and try again, or copy the line and add it by hand as line 2.");

                    setup.Add = new HeldSetupAdd(addEntered, addHeld, readOnly).Add;
                    host.ClearFocus();

                    var openScript = host.Find<Button>(new VisibleControlNamed("Open the hook script").Matches);
                    var adding = row.AddCommand.ExecuteAsync(null);

                    try
                    {
                        await addEntered.Task;
                        host.Pump();
                        Assert.False(checkAgain.IsEffectivelyEnabled);
                        Assert.False(host.Find<Button>(new VisibleControlNamed("Copy the hook line").Matches).IsEffectivelyEnabled);
                        Assert.False(openScript.IsEffectivelyEnabled);

                        var status = host.Find<ItemsControl>(new VisibleControlWithName("GroupList").Matches);

                        Assert.Equal("Adding", AutomationProperties.GetName(status));
                        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(status));
                        host.Save(folder, $"doctor-adding-{theme}-1440.png");
                    }
                    finally
                    {
                        addHeld.Set();
                        await adding;
                    }

                    host.Pump();
                    Assert.True(openScript.IsEffectivelyEnabled);
                    host.Save(folder, $"doctor-failed-{theme}-1440.png");
                    setup.Add = hook.Add;
                    shell.Clock.Now = checkedAt.AddMinutes(2);
                    await row.AddCommand.ExecuteAsync(null);
                    host.Pump();
                    host.Save(folder, $"doctor-added-{theme}-1440.png");

                    hook.Added = false;
                    hook.Managed = true;
                    shell.Clock.Now = checkedAt;
                    await shell.Model.Doctor.CheckAsync();
                    host.ClearFocus();
                    host.Pump();

                    var entry = shell.Model.Doctor.Groups[0].Checks[0].EntryLines;

                    Assert.NotEmpty(entry);

                    foreach(var line in entry)
                    {
                        Assert.False(line.HasNumber);
                    }

                    Assert.Equal(5, CountPlusLines(entry));
                    host.Save(folder, $"doctor-other-{theme}-1440.png");
                }
            }
        }
    }

    private static SetupReport Failure(string problem, string remedy)
    {
        return new SetupReport(new string[] { problem, remedy }, true);
    }

    private static int CountPlusLines(IReadOnlyList<FileLineViewModel> lines)
    {
        var count = 0;

        foreach(var line in lines)
        {
            if(line.ShowsPlus)
                count++;
        }

        return count;
    }
}