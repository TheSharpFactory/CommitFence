using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.Cli.Commands;
using CF.Core.Review;
using Xunit;

namespace CF.Integration.Tests;

public sealed class FixReviewTests
{
    [AvaloniaFact]
    public async Task CommandAndReviewApplyIdenticalBytesAndFocusMovesToTheNextFinding()
    {
        using var scratch = new TestFolder();
        var fixture = new FixReviewFixture(scratch.Path);
        using var shell = new ShellHost(fileRules: FixReviewFixture.FileRules, fixes: fixture, parentFolder: scratch.Path);
        shell.Review.Result = _ => fixture.Result();
        File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var folder = shell.RepositoryPath;
        var environment = new CommandEnvironment(folder, folder, Path.Combine(folder, "commitfence"), TextReader.Null, output, error, false);
        var services = shell.Services;
        var runner = new CommandRunner(services.ProductInfo, services.Rules, services.Review, services.Setup, services.Updater, environment, fixes: services.Fixes);

        Assert.Equal(ExitCode.Passed, runner.Run(["fix", "IDE0011", FixReviewFixture.Source, "--staged", "--apply"]));
        Assert.Contains("Applied the fix to InvoiceTotals.cs. Review again before you push.", output.ToString(), StringComparison.Ordinal);
        var commandBytes = File.ReadAllBytes(fixture.PathToSource);
        File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);

        using var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 1040 });
        shell.Model.ShowReview();
        await shell.Model.Review.RunCommand.ExecuteAsync(null);
        var findings = Assert.Single(shell.Model.Review.FileGroups).Findings;
        var first = findings[0];
        await first.Preparation!;
        host.Pump();

        var header = host.Find<Button>(button => ReferenceEquals(button.DataContext, first) && button.Classes.Contains("findinghead"));
        Assert.NotNull(header);
        Assert.True(header.Focus());
        host.Press(PhysicalKey.Tab);
        var apply = Assert.IsType<Button>(host.Window.FocusManager?.GetFocusedElement());
        Assert.Equal("Apply fix", AutomationProperties.GetName(apply));
        host.Press(PhysicalKey.Enter);
        await first.ApplyFixCommand.ExecutionTask!;
        host.Pump();

        Assert.True(first.IsFixed);
        Assert.False(first.IsOpen);
        Assert.Equal(FixReviewFixture.After, commandBytes);
        Assert.Equal(commandBytes, File.ReadAllBytes(fixture.PathToSource));
        Assert.Same(findings[1], Assert.IsType<Button>(host.Window.FocusManager?.GetFocusedElement()).DataContext);

        findings[1].IsOpen = true;
        await findings[1].Preparation!;
        await findings[1].ApplyFixCommand.ExecuteAsync(null);
        Assert.Equal("The file changed after the review. Review again to fix this one.", findings[1].FixProblem);
        Assert.Equal(2, fixture.Previews);
        Assert.Equal(commandBytes, File.ReadAllBytes(fixture.PathToSource));
    }
}
