using Avalonia.Headless.XUnit;
using Avalonia.Automation;
using Avalonia.Input;
using CF.App.Parts;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.Core.Services;
using CF.Core.Setup;
using Xunit;

namespace CF.App.Tests;

/// <summary>Setup actions through the same view models as the two screens.</summary>
public sealed class SetupScreenTests
{
    [AvaloniaFact]
    public async Task RulesStartsSettingsAndLeavesTheEditorConfigListAvailable()
    {
        var setup = new FakeSetupService();
        using var shell = new ShellHost(settings: null, fileRules: [RulesHost.ScopedRule()], setup: setup);
        var rules = shell.Model.Rules;
        await Signals.FileRulesArrived(rules);

        Assert.True(rules.NeedsSetup);
        Assert.True(rules.ShowsNoRuleBlock);
        Assert.Contains(rules.Items, item => item is CF.App.Rules.FileRuleRowViewModel);
        Assert.Null(rules.SelectedItem);
        await rules.StartSettingsCommand.ExecuteAsync(null);

        Assert.False(rules.NeedsSetup);
        Assert.Null(rules.SetupError);
        Assert.Equal("No rules yet", rules.NoRuleHeading);
        Assert.Equal("Wrote commitfence.json at the root of invoicing, 12:00.", rules.SetupConfirmation);
        Assert.Equal(SetupService.StarterSettings, File.ReadAllText(Path.Combine(shell.RepositoryPath, "commitfence.json")));
        shell.Model.CurrentScreen = Screen.Review;
        Assert.Null(rules.SetupConfirmation);
    }

    [AvaloniaFact]
    public async Task StartingKeepsTheButtonEnabledAndFocusedButWillNotStartTwice()
    {
        var setup = new FakeSetupService();
        using var shell = new ShellHost(settings: null, setup: setup);
        using var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 });
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starts = 0;
        setup.Start = _ =>
        {
            if(Interlocked.Increment(ref starts) == 1)
                entered.SetResult();

            release.Wait();
            return new SetupReport(["Could not write commitfence.json."], true);
        };
        var start = host.Find<BusyButton>(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == "Start CommitFence here");
        Assert.NotNull(start);
        Assert.True(start.Focus(NavigationMethod.Tab));
        host.Press(PhysicalKey.Enter);
        try
        {
            await entered.Task;
            Assert.True(start.IsEffectivelyEnabled);
            Assert.True(host.HasFocusWithin(start));
            Assert.Equal("Starting, busy", AutomationProperties.GetName(start));
            host.Press(PhysicalKey.Enter);
            host.Press(PhysicalKey.Space);
            await shell.Model.Rules.StartSettingsCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
            await shell.Model.Rules.StartSettingsCommand.ExecutionTask!;
        }

        Assert.Equal(1, starts);
        Assert.True(host.HasFocusWithin(start));
        Assert.Equal("Try again", AutomationProperties.GetName(start));
    }

    [AvaloniaFact]
    public async Task DoctorPreviewsTheLineThenChecksAgainAfterAdding()
    {
        var setup = new FakeSetupService();
        using var shell = new ShellHost(setup: setup);
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var added = false;
        var writes = 0;
        setup.Add = (_, addition) =>
        {
            if(Interlocked.Increment(ref writes) == 1)
                entered.SetResult();

            release.Wait();
            Assert.Equal(".husky/pre-push", addition.ShownPath);
            Assert.Equal(2, addition.After.Line);
            added = true;
            return new SetupReport([], false);
        };
        shell.Doctor.Answer = folder => FakeDoctorService.HookSetupReport(folder, added);
        var doctor = shell.Model.Doctor;
        await doctor.CheckAsync();
        var row = doctor.Groups[0].Checks[0];

        Assert.True(row.CanAdd);
        Assert.Equal("After adding, 3 lines, line 2 added", row.PreviewName);
        var adding = row.AddCommand.ExecuteAsync(null);
        try
        {
            await entered.Task;
            doctor.AgainCommand.Execute(null);
            await doctor.CheckAsync();
            await row.AddCommand.ExecuteAsync(null);
            Assert.Single(shell.Doctor.Folders);
        }
        finally
        {
            release.Set();
            await adding;
        }

        Assert.True(added);
        Assert.Equal(1, writes);
        Assert.Equal(2, shell.Doctor.Folders.Count);
        Assert.True(doctor.IsReady);
        Assert.Contains(doctor.Groups[0].Checks[0].Found, part => part.Text.Contains("CommitFence added it at", StringComparison.Ordinal));
    }
}
