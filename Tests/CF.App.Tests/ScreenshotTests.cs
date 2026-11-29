using System;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.Core.Code;
using CF.Core.Findings;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// Not a test of behaviour: the pictures of the screens, for the designer and the people who judge the design. They are saved when
/// the environment variable CF_SCREENSHOTS names a folder; without it nothing is done.
/// </summary>
public sealed class ScreenshotTests
{
    // the app has one theme, dark
    private static readonly string[] _themes = new string[] { "dark" };

    private static string Variable { get; } = "CF_SCREENSHOTS";

    /// <summary>
    /// The states of the design of the Rules screen are saved as pictures when the environment variable names a folder, and the
    /// test is skipped when it does not.
    /// </summary>
    [AvaloniaFact]
    public async Task RulesDesignStatesAreSavedWhenAFolderIsNamed()
    {
        var folder = Environment.GetEnvironmentVariable(Variable);

        if(string.IsNullOrWhiteSpace(folder))
            Assert.Skip(Variable + " names no folder.");

        await RuleFieldsPictures.SaveRound67RulesAsync(folder);
    }

    /// <summary>
    /// Every screen is saved as pictures, in each theme and size, when the environment variable names a folder, and the test is
    /// skipped when it does not.
    /// </summary>
    [AvaloniaFact]
    public async Task EachScreenIsSavedWhenAFolderIsNamed()
    {
        var folder = Environment.GetEnvironmentVariable(Variable);

        if(string.IsNullOrWhiteSpace(folder))
            Assert.Skip(Variable + " names no folder.");

        foreach(var theme in _themes)
        {
            var fileRules = new FileRule[]
            {
                RulesHost.ScopedRule(),
                RulesHost.FileRule(new FileRuleSample
                {
                    Id = "CA1000",
                    Title = "Do not declare static members on generic types",
                    State = FileRuleState.On,
                    Severity = Severity.Block,
                    Line = 4
                }),
                RulesHost.FileRule(new FileRuleSample
                {
                    Id = "CA1822",
                    Title = "Mark members as static",
                    State = FileRuleState.On,
                    Severity = Severity.Warn,
                    Line = 8,
                    Setting = "warning"
                }),
                RulesHost.FileRule(new FileRuleSample
                {
                    Id = "IDE0005",
                    Title = "Remove unnecessary usings",
                    State = FileRuleState.Off,
                    Severity = null,
                    Line = 12,
                    Setting = "silent"
                })
            };

            using(var reviewShell = new ShellHost(new ShellHostParts { FileRules = fileRules }))
            {
                reviewShell.Review.Result = ReviewRefusedPictures.RefusedPush;

                var arrived = Signals.FileRulesArrived(reviewShell.Model.Rules);
                var window = new MainWindow
                {
                    DataContext = reviewShell.Model,
                    Width = 1440,
                    Height = 900,
                    RequestedThemeVariant = ThemeVariant.Dark
                };

                using(var host = new ViewHost(window))
                {
                    var session = new ScreenshotSession
                    {
                        Folder = folder,
                        Theme = theme,
                        FileRules = fileRules,
                        Window = window,
                        Host = host,
                        Shell = reviewShell
                    };

                    await arrived;
                    await RuleListPictures.SaveAsync(session);
                    await ReviewRefusedPictures.SaveAsync(session);
                    await ReviewFixPictures.SaveAsync(folder, theme, host);
                    await RuleFieldsPictures.SaveAsync(folder, theme);
                    await ReviewFilesPictures.SaveAsync(folder, theme);

                    using(var cleanShell = new ShellHost(new ShellHostParts { FileRules = fileRules }))
                    {
                        session.Shell = cleanShell;
                        window.DataContext = cleanShell.Model;
                        await FramePictures.SaveAsync(session);
                        await DoctorPictures.SaveAsync(session);
                        await SetupPictures.SaveAsync(session);
                        window.DataContext = cleanShell.Model;
                        host.Pump();
                        await SettingsPictures.SaveAsync(session);
                        await ArchitecturePictures.SaveAsync(folder, theme);
                        await ExemptionPictures.SaveAsync(folder, theme);
                        await DashboardPictures.SaveAsync(folder, theme);
                    }
                }
            }
        }
    }
}