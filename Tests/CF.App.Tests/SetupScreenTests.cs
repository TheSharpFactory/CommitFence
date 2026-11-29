using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using CF.App.Doctor;
using CF.App.Parts;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Screens;
using CF.App.Tests.Support.Setup;
using CF.Core.Code;
using CF.Core.Services;
using CF.Core.Setup;
using Xunit;

namespace CF.App.Tests;

/// <summary>Setup actions through the same view models as the two screens.</summary>
public sealed class SetupScreenTests
{
    private static readonly string[] _commandShellSwitches = new string[] { "/d", "/q" };

    private static readonly string[] _unwrittenLines = new string[] { "Could not write commitfence.json." };

    private static readonly string[] _accessDeniedLines = new string[] { "Could not write commitfence.json: access denied.", "Check the folder permissions." };

    /// <summary>
    /// Starting CommitFence in a folder with no settings file writes it, says so and offers the commit of it, moves the focus to
    /// New rule, and leaves the list of the rules of .editorconfig available, at both widths of the screen.
    /// </summary>
    /// <param name="width">The width of the window.</param>
    [AvaloniaTheory]
    [InlineData(1100)]
    [InlineData(1440)]
    public async Task RulesStartsSettingsAndLeavesTheEditorConfigListAvailable(int width)
    {
        var setup = new FakeSetupService();

        using(var shell = new ShellHost(new ShellHostParts
        {
            Settings = null,
            FileRules = new FileRule[] { RulesHost.ScopedRule() },
            Setup = setup
        }))
        {
            var rules = shell.Model.Rules;

            await Signals.FileRulesArrived(rules);

            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = width, Height = 900 }))
            {
                Assert.True(rules.Setup.NeedsSetup);
                Assert.Equal("Not written yet", rules.Setup.SetupState);
                Assert.Equal(!rules.IsOnePane, rules.ShowsNoRuleBlock);
                Assert.True(HasFileRuleRow(rules.Items));
                Assert.Null(rules.SelectedItem);

                var start = host.Find<BusyButton>(new VisibleControlNamed("Start CommitFence here").Matches);

                Assert.NotNull(start);
                Assert.True(start.Focus(NavigationMethod.Tab));
                await rules.Setup.StartSettingsCommand.ExecuteAsync(null);
                host.Pump();

                Assert.False(rules.Setup.NeedsSetup);
                Assert.Null(rules.Setup.SetupError);
                Assert.Equal("Written", rules.Setup.SetupState);
                Assert.Equal("No rules yet", rules.NoRuleHeading);
                Assert.Equal("Started: commitfence.json is written, with no rules yet.", rules.Setup.SetupConfirmation);
                Assert.Equal("Today, 12:00", rules.Setup.SetupWrittenAt);

                var step = Assert.IsType<SetupNextStep>(rules.Setup.CommitSettings);

                Assert.Equal("Commit and share commitfence.json so the team gets the same rules.", step.Lead + step.Detail);

                var git = $"git -C \"{shell.RepositoryPath.Replace('\\', '/')}\"";

                Assert.Equal($"{git} add commitfence.json", string.Join(' ', step.AddWords));
                Assert.Equal($"{git} commit -m \"Add CommitFence settings\" -- commitfence.json", string.Join(' ', step.CommitWords));
                Assert.Equal($"{git} add commitfence.json && {git} commit -m \"Add CommitFence settings\" -- commitfence.json", step.Command);
                Assert.Single(host.FindAll<TextBlock>(new VisibleControlNamed(rules.Setup.SetupConfirmation).Matches));
                Assert.Single(host.FindAll<Button>(new ButtonOfCommand(rules.OpenSettingsFileCommand).Matches));

                var newRule = host.Find<Button>(new ControlWithName("NewRuleButton").Matches);

                Assert.NotNull(newRule);
                Assert.True(host.HasFocusWithin(newRule));
                Assert.Equal(SetupService.StarterSettings, File.ReadAllText(Path.Combine(shell.RepositoryPath, "commitfence.json")));
                shell.Model.CurrentScreen = Screen.Review;
                Assert.Null(rules.Setup.SetupConfirmation);
            }
        }
    }

    /// <summary>
    /// The command that the two-line preview of the commit copies adds and commits only the settings file of a repository with a
    /// space in its path, and leaves the file that was already staged staged.
    /// </summary>
    [AvaloniaFact]
    public async Task TwoLineGitPreviewCopiesACommandThatCommitsOnlyTheSetupFile()
    {
        using(var folder = new TestFolder())
        {
            var repository = Path.Combine(folder.Path, "repository with spaces");

            Directory.CreateDirectory(repository);

            var config = Path.Combine(folder.Path, "gitconfig");

            File.WriteAllText(config, "[user]\n    name = Setup Test\n    email = setup@example.invalid\n");

            var run = new IsolatedProcessRun(repository, config);

            try
            {
                await run.GitAsync("init");
                File.WriteAllText(Path.Combine(repository, "commitfence.json"), SetupService.StarterSettings);
                File.WriteAllText(Path.Combine(repository, "unrelated.txt"), "Already staged");
                await run.GitAsync("add", "unrelated.txt");

                var clipboard = new FakeClipboard();
                var step = new SetupNextStep(new SetupNextStepParts
                {
                    WorktreeRoot = repository,
                    Path = "commitfence.json",
                    Detail = "so the team gets the same rules.",
                    Message = "Add CommitFence settings",
                    Clipboard = new FixedClipboardSource(clipboard).Clipboard
                });

                await step.Copy.CopyCommand.ExecuteAsync(null);
                step.Copy.EndCopied();

                Assert.Contains($"\"{repository.Replace('\\', '/')}\"", step.AddWords);
                Assert.Equal($"{string.Join(' ', step.AddWords)} && {string.Join(' ', step.CommitWords)}", clipboard.Text);

                if(OperatingSystem.IsWindows())
                {
                    await run.RunAsync("cmd.exe", folder.Path, _commandShellSwitches, $"{clipboard.Text}\r\nexit /b %ERRORLEVEL%\r\n");
                }
                else
                {
                    await run.RunAsync("/bin/sh", folder.Path, Array.Empty<string>(), clipboard.Text + "\n");
                }

                Assert.Equal("commitfence.json", await run.GitAsync("show", "--format=", "--name-only", "HEAD"));
                Assert.Equal("unrelated.txt", await run.GitAsync("diff", "--cached", "--name-only"));
            }
            finally
            {
                // Git objects are read-only on Windows and would prevent the test folder from being removed.
                if(OperatingSystem.IsWindows())
                {
                    foreach(var file in Directory.EnumerateFiles(repository, "*", SearchOption.AllDirectories))
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                    }
                }
            }
        }
    }

    /// <summary>
    /// The New rule button is outlined until the settings file exists and is the main button once it does.
    /// </summary>
    [AvaloniaFact]
    public async Task NewRuleIsFilledOnlyAfterTheSettingsFileExists()
    {
        using(var shell = new ShellHost(new ShellHostParts { Settings = null, Setup = new FakeSetupService() }))
        {
            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                var newRule = host.Find<Button>(new ControlWithName("NewRuleButton").Matches);

                Assert.Contains("outlined", newRule.Classes);
                Assert.DoesNotContain("main", newRule.Classes);

                await shell.Model.Rules.Setup.StartSettingsCommand.ExecuteAsync(null);
                host.Pump();

                Assert.True(File.Exists(Path.Combine(shell.RepositoryPath, "commitfence.json")));
                Assert.Contains("main", newRule.Classes);
                Assert.DoesNotContain("outlined", newRule.Classes);
            }
        }
    }

    /// <summary>
    /// A start that failed shows its error and a Copy button for the starter text; while the start is tried again the error is
    /// cleared, and when the file has been written by hand in the meantime it is loaded and not written over.
    /// </summary>
    [AvaloniaFact]
    public async Task FailedStartClearsItsErrorWhileRetryingAndLoadsTheFileWrittenByHand()
    {
        var readOnly = "Could not write commitfence.json: the folder is read-only.";
        var remedy = "Nothing was written. Make the folder writable and try again, or copy the three lines and create the file yourself.";
        var setup = new FakeSetupService { Start = new FixedSetupStart(new SetupReport(new string[] { readOnly, remedy }, true)).Report };

        using(var shell = new ShellHost(new ShellHostParts { Settings = null, Setup = setup }))
        {
            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                var clipboard = new FakeClipboard();
                var rules = shell.Model.Rules;

                rules.Setup.Clipboard = clipboard;
                await rules.Setup.StartSettingsCommand.ExecuteAsync(null);
                host.Pump();

                Assert.Equal("Not written", rules.Setup.SetupState);
                Assert.Equal(readOnly, rules.Setup.SetupError);
                Assert.Equal(remedy, rules.Setup.SetupErrorDetail);

                var copy = host.Find<Button>(new VisibleControlNamed("Copy").Matches);

                Assert.NotNull(copy);
                Assert.True(copy.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Enter);
                await rules.Setup.CopyStarter.CopyCommand.ExecutionTask;
                Assert.Equal(SetupService.StarterSettings, clipboard.Text);
                Assert.Equal("Copied", AutomationProperties.GetName(copy));
                rules.Setup.CopyStarter.EndCopied();
                Assert.Equal("Copy", AutomationProperties.GetName(copy));

                using(var release = new ManualResetEventSlim())
                {
                    var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                    setup.Start = new HeldSetupStart(entered, release, new SetupReport(_accessDeniedLines, true)).Report;

                    var retrying = rules.Setup.StartSettingsCommand.ExecuteAsync(null);

                    try
                    {
                        await entered.Task;
                        host.Pump();
                        Assert.Null(rules.Setup.SetupState);
                        Assert.Null(rules.Setup.SetupError);
                        Assert.Null(rules.Setup.SetupErrorDetail);
                        Assert.False(copy.IsEffectivelyVisible);
                    }
                    finally
                    {
                        release.Set();
                        await retrying;
                    }

                    host.Pump();
                    Assert.Equal("Could not write commitfence.json: access denied.", rules.Setup.SetupError);
                    Assert.Equal("Check the folder permissions.", rules.Setup.SetupErrorDetail);
                    Assert.True(copy.IsEffectivelyVisible);

                    File.WriteAllText(Path.Combine(shell.RepositoryPath, "commitfence.json"), SettingsText.Four);
                    setup.Start = StartThatMustNotWrite;
                    await rules.Setup.StartSettingsCommand.ExecuteAsync(null);
                    host.Pump();
                    Assert.False(rules.Setup.NeedsSetup);
                    Assert.Null(rules.Setup.SetupError);
                    Assert.True(HasTeamRuleRow(rules.Items));

                    var newRule = host.Find<Button>(new VisibleControlNamed("New rule").Matches);

                    Assert.NotNull(newRule);
                    Assert.True(newRule.IsFocused);
                }
            }
        }
    }

    /// <summary>
    /// A settings file that appears while a start fails to write is read afterwards: the open draft keeps its work and sees the
    /// ids of a valid file, and a file that cannot be read puts a banner on the screen.
    /// </summary>
    /// <param name="contents">The text of the file that appears.</param>
    /// <param name="isValid">Whether that text is a valid settings file.</param>
    [AvaloniaTheory]
    [InlineData(SettingsText.Four, true)]
    [InlineData("{", false)]
    public async Task StartReloadsAFileThatAppearsDuringAFailedWrite(string contents, bool isValid)
    {
        using(var release = new ManualResetEventSlim())
        {
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var setup = new FakeSetupService { Start = new RacedSetupStart(entered, release, contents).Report };

            using(var shell = new ShellHost(new ShellHostParts { Settings = null, Setup = setup }))
            {
                var rules = shell.Model.Rules;

                rules.NewRule();

                var draft = rules.CurrentPage;

                draft.Title = "No methods";
                draft.ArtifactName = "method";
                draft.IsForbid = true;

                Assert.True(draft.SaveCommand.CanExecute(null));

                var starting = rules.Setup.StartSettingsCommand.ExecuteAsync(null);

                try
                {
                    await entered.Task;
                    Assert.False(draft.SaveCommand.CanExecute(null));
                    draft.SaveCommand.Execute(null);
                    rules.SaveOpenRule();
                    Assert.False(File.Exists(Path.Combine(shell.RepositoryPath, "commitfence.json")));
                }
                finally
                {
                    release.Set();
                    await starting;
                }

                Assert.Equal(!isValid, draft.SaveCommand.CanExecute(null));

                if(isValid)
                {
                    Assert.Contains("TEAM001 is taken by", draft.Head.IdLine, StringComparison.Ordinal);
                    draft.Id = "TEAM005";
                    Assert.True(draft.SaveCommand.CanExecute(null));
                }

                Assert.False(rules.Setup.NeedsSetup);
                Assert.Null(rules.Setup.SetupError);
                Assert.Null(rules.Setup.SetupConfirmation);
                Assert.Equal(isValid, HasTeamRuleRow(rules.Items));

                if(isValid)
                {
                    Assert.Null(rules.BannerText);
                }
                else
                {
                    Assert.Contains("commitfence.json", rules.BannerText, StringComparison.Ordinal);
                }
            }
        }
    }

    /// <summary>
    /// While a start runs its button stays enabled and focused and says it is busy, New rule is disabled, a second press starts
    /// nothing, and when the start fails the button offers to try again.
    /// </summary>
    [AvaloniaFact]
    public async Task StartingKeepsTheButtonEnabledAndFocusedButWillNotStartTwice()
    {
        var setup = new FakeSetupService();

        using(var shell = new ShellHost(new ShellHostParts { Settings = null, Setup = setup }))
        {
            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                using(var release = new ManualResetEventSlim())
                {
                    var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    var held = new HeldSetupStart(entered, release, new SetupReport(_unwrittenLines, true));

                    setup.Start = held.Report;

                    var start = host.Find<BusyButton>(new VisibleControlNamed("Start CommitFence here").Matches);

                    Assert.NotNull(start);

                    var rules = shell.Model.Rules;
                    var newRule = host.Find<Button>(new ControlWithName("NewRuleButton").Matches);

                    Assert.True(start.Focus(NavigationMethod.Tab));
                    host.Press(PhysicalKey.Enter);

                    var starting = shell.Model.Rules.Setup.StartSettingsCommand.ExecutionTask;

                    try
                    {
                        await entered.Task;
                        Assert.True(start.IsEffectivelyEnabled);
                        Assert.True(host.HasFocusWithin(start));
                        Assert.Equal("Starting, busy", AutomationProperties.GetName(start));
                        Assert.Null(rules.Setup.SetupState);
                        Assert.False(rules.NewRuleFromHeadCommand.CanExecute(null));
                        Assert.False(newRule.IsEffectivelyEnabled);
                        host.Press(PhysicalKey.Enter);
                        host.Press(PhysicalKey.Space);
                        await shell.Model.Rules.Setup.StartSettingsCommand.ExecuteAsync(null);
                    }
                    finally
                    {
                        release.Set();
                        await starting;
                    }

                    Assert.Equal(1, held.Starts);
                    Assert.True(rules.NewRuleFromHeadCommand.CanExecute(null));
                    Assert.True(host.HasFocusWithin(start));
                    Assert.Equal("Try again", AutomationProperties.GetName(start));
                }
            }
        }
    }

    /// <summary>
    /// The rows that show the hook line in a narrow window join back into the original line, and only the first row has its line
    /// number.
    /// </summary>
    [Fact]
    public void DisplayedHookRowsRejoinToTheOriginalLine()
    {
        var line = new FileLine(2, HookLine.PrePush);
        var rows = HookDisplayRows.For(line).ToList();
        var texts = new List<string>();

        foreach(var row in rows)
        {
            texts.Add(row.Text.TrimStart());
        }

        Assert.Equal(6, rows.Count);
        Assert.Equal(2, rows[0].Number);

        foreach(var row in rows.Skip(1))
        {
            Assert.Equal(0, row.Number);
        }

        Assert.Equal(HookLine.PrePush, string.Join(' ', texts));
    }

    /// <summary>
    /// After Doctor adds the line to a team's hook script, the commit step copies the command that adds and commits that script,
    /// goes on being the same step while the script is the same, and goes away when the hook is found in another script.
    /// </summary>
    [AvaloniaFact]
    public async Task DoctorCommitStepCopiesTheScriptDoctorActuallyEdited()
    {
        var script = "hooks/team-pre-push";
        var setup = new FakeSetupService();

        using(var shell = new ShellHost(new ShellHostParts { Setup = setup }))
        {
            var clipboard = new FakeClipboard();
            var doctor = shell.Model.Doctor;
            var write = new ScriptHookWrite(script, shell.RepositoryPath);

            doctor.Clipboard = clipboard;
            setup.Add = write.Add;
            shell.Doctor.Answer = write.Report;
            await doctor.CheckAsync();
            await doctor.Groups[0].Checks[0].AddCommand.ExecuteAsync(null);

            var step = Assert.IsType<SetupNextStep>(doctor.Groups[0].Checks[0].CommitHook);

            Assert.Equal("Commit and share hooks/team-pre-push so the team's pushes run CommitFence; each teammate needs CommitFence installed on their machine (Doctor checks it).",
                step.Lead + step.Detail);
            await step.Copy.CopyCommand.ExecuteAsync(null);
            step.Copy.EndCopied();

            var git = $"git -C \"{shell.RepositoryPath.Replace('\\', '/')}\"";

            Assert.Equal($"{git} add hooks/team-pre-push && {git} commit -m \"Run CommitFence before each push\" -- hooks/team-pre-push", clipboard.Text);

            await doctor.CheckAsync();
            Assert.Same(step, doctor.Groups[0].Checks[0].CommitHook);

            write.ActiveScript = "different-hooks/team-pre-push";
            await doctor.CheckAsync();

            var row = doctor.Groups[0].Checks[0];

            Assert.True(row.ShowsPass);
            Assert.Null(row.CommitHook);
            Assert.False(SaysCommitFenceAddedIt(row.Found));

            write.ActiveScript = script;
            await doctor.CheckAsync();
            Assert.Null(doctor.Groups[0].Checks[0].CommitHook);
        }
    }

    /// <summary>
    /// Doctor previews the line it will add, keeps its other actions off while the write is held, checks again once the line is
    /// written, and announces that the write finished.
    /// </summary>
    [AvaloniaFact]
    public async Task DoctorPreviewsTheLineThenChecksAgainAfterAdding()
    {
        var setup = new FakeSetupService();

        using(var shell = new ShellHost(new ShellHostParts { Setup = setup }))
        {
            using(var release = new ManualResetEventSlim())
            {
                var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var write = new HeldHookWrite(entered, release);

                setup.Add = write.Add;
                shell.Doctor.Answer = write.Report;

                var doctor = shell.Model.Doctor;
                var announcements = new List<string>();

                doctor.HookWriteFinished += announcements.Add;
                await doctor.CheckAsync();

                var row = doctor.Groups[0].Checks[0];

                Assert.True(row.CanAdd);
                Assert.Equal("After adding, 3 lines, line 2 added", row.PreviewName);

                var open = OpenActionOf(row).OpenCommand;

                Assert.True(open.CanExecute(null));

                var adding = row.AddCommand.ExecuteAsync(null);

                try
                {
                    await entered.Task;
                    Assert.False(doctor.AgainCommand.CanExecute(null));

                    var copy = CopyActionOf(row).Copy;

                    Assert.False(copy.CopyCommand.CanExecute(null));
                    Assert.False(open.CanExecute(null));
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

                Assert.True(write.Added);
                Assert.Equal(1, write.Writes);
                Assert.Equal(2, shell.Doctor.Folders.Count);
                Assert.True(doctor.IsReady);
                Assert.True(doctor.AgainCommand.CanExecute(null));
                Assert.True(open.CanExecute(null));
                Assert.True(SaysCommitFenceAddedIt(doctor.Groups[0].Checks[0].Found));
                Assert.Contains(".husky/pre-push", Assert.Single(announcements), StringComparison.Ordinal);
            }
        }
    }

    private static SetupReport StartThatMustNotWrite(string folder)
    {
        throw new InvalidOperationException("The starter must not write over a file.");
    }

    private static bool HasFileRuleRow(IEnumerable items)
    {
        foreach(var item in items)
        {
            if(item is Rules.FileRuleRowViewModel)
                return true;
        }

        return false;
    }

    private static bool HasTeamRuleRow(IEnumerable items)
    {
        foreach(var item in items)
        {
            if(item is Rules.TeamRuleRowViewModel)
                return true;
        }

        return false;
    }

    private static bool SaysCommitFenceAddedIt(IReadOnlyList<DoctorTextPart> parts)
    {
        foreach(var part in parts)
        {
            if(part.Text.Contains("CommitFence added it at", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static DoctorActionViewModel OpenActionOf(DoctorCheckViewModel row)
    {
        var matches = new List<DoctorActionViewModel>();

        foreach(var action in row.Actions)
        {
            if(action.IsOpen)
                matches.Add(action);
        }

        return Assert.Single(matches);
    }

    private static DoctorActionViewModel CopyActionOf(DoctorCheckViewModel row)
    {
        var matches = new List<DoctorActionViewModel>();

        foreach(var action in row.Actions)
        {
            if(action.IsCopy)
                matches.Add(action);
        }

        return Assert.Single(matches);
    }
}