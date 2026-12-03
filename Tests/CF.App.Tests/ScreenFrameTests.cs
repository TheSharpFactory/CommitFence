using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using CF.App.Parts;
using CF.App.Rules;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Screens;
using CF.Core.Updates;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The rail and the frame of the five screens that come after Rules and Review: the seven screens by name, the frame's two columns
/// and its one, the lines of a file that wrap, and which screens read a file again when it changes outside the app.
/// </summary>
public sealed class ScreenFrameTests
{
    private static readonly PhysicalKey[] _digits = new PhysicalKey[] { PhysicalKey.Digit1, PhysicalKey.Digit2, PhysicalKey.Digit3, PhysicalKey.Digit4, PhysicalKey.Digit5, PhysicalKey.Digit6, PhysicalKey.Digit7 };

    /// <summary>
    /// The rail lists the seven screens, none of them drawn disabled, and opens each one by selection and by Ctrl+1 to Ctrl+7.
    /// </summary>
    [AvaloniaFact]
    public void RailOpensEachOfTheSevenScreens()
    {
        using(var shell = new ShellHost())
        {
            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                var rail = host.Find<ListBox>(new ControlWithName("Rail").Matches);

                // seven items, none drawn disabled
                Assert.Equal(7, rail.ItemCount);

                foreach(var item in rail.Items.OfType<ListBoxItem>())
                {
                    Assert.True(item.IsEnabled);
                }

                var screens = Enum.GetValues<Screen>();

                for(var i = 0; i < screens.Length; i++)
                {
                    // by selection, from the top group and the bottom group alike
                    rail.SelectedIndex = i;
                    host.Pump();

                    Assert.Equal(screens[i], shell.Model.CurrentScreen);
                    Assert.Equal(i, rail.SelectedIndex);
                    Assert.Single(host.FindAll<Control>(IsShownScreenView));
                }

                // and by Ctrl+1 to Ctrl+7, which the keys name in the rail's order
                shell.Model.CurrentScreen = Screen.Rules;

                for(var i = screens.Length - 1; i >= 0; i--)
                {
                    host.Press(_digits[i], RawInputModifiers.Control);

                    Assert.Equal(screens[i], shell.Model.CurrentScreen);
                }
            }
        }
    }

    /// <summary>
    /// The frame has the panel beside the main column from 1304 wide and one column under that, and a failed update's notice keeps
    /// every one of its buttons in view and reached by Tab.
    /// </summary>
    [AvaloniaFact]
    public async Task FrameHasThePanelBesideTheMainColumnFrom1304AndOneColumnUnder()
    {
        using(var shell = new ShellHost())
        {
            shell.Stats.Report = DashboardPictures.Month();
            shell.Model.CurrentScreen = Screen.Dashboard;
            await shell.Model.Dashboard.AgainCommand.ExecutionTask;

            var window = new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 };

            using(var host = new ViewHost(window))
            {
                var frame = host.Find<ScreenFrame>(ShownControl.Matches);

                frame.Main = new Border { Height = 200 };
                frame.Panel = new TextBlock { Text = "A panel", Height = 100 };
                host.Pump();

                // two columns: the main column takes the rest (916 at 1440), the panel is 340 and stands to its right
                var main = frame.Regions[1];
                var panel = frame.Regions[2];

                Assert.False(frame.IsOnePane);
                Assert.Equal(916, main.Bounds.Width, 1);
                Assert.Equal(340, panel.Bounds.Width, 1);
                Assert.True(panel.TranslatePoint(new Point(0, 0), frame).Value.X >= main.TranslatePoint(new Point(main.Bounds.Width, 0), frame).Value.X);

                // one column of 624 at 760, the panel under the main column's content, as wide as it
                window.Width = 760;
                host.Pump();

                Assert.True(frame.IsOnePane);
                Assert.Equal(624, panel.Bounds.Width, 1);
                Assert.Equal(main.TranslatePoint(new Point(0, 0), frame).Value.X, panel.TranslatePoint(new Point(0, 0), frame).Value.X, 1);
                Assert.True(panel.TranslatePoint(new Point(0, 0), frame).Value.Y >= main.TranslatePoint(new Point(0, 200), frame).Value.Y);

                // at the window's smallest (760 by 560) with a failed update, the notice takes its own row and every button of it is in view
                // and reached by Tab
                window.Height = 560;
                shell.Updater.Result = FakeUpdater.Available("9.0.0.0");
                shell.Updater.InstallFailure = new UpdateException("The download does not match the signed list of checksums, so nothing was changed.");
                await shell.Model.Updates.CheckAsync(false);
                await shell.Model.Updates.InstallAsync();
                host.Pump();

                var names = new string[] { "CloseButton", "ReleasePageButton", "TryAgainButton" };
                var buttons = new List<Button>();

                foreach(var name in names)
                {
                    buttons.Add(host.Find<Button>(new VisibleControlWithName(name).Matches));
                }

                foreach(var button in buttons)
                {
                    var top = button.TranslatePoint(new Point(0, 0), window).Value.Y;

                    Assert.True(top >= 0 && top + button.Bounds.Height <= window.Bounds.Height, $"{button.Name} is out of view");
                }

                var reached = new HashSet<string>(StringComparer.Ordinal);

                for(var i = 0; i < 40; i++)
                {
                    host.Press(PhysicalKey.Tab);
                    reached.Add(NameOfFocusedControl(host));
                }

                foreach(var name in names)
                {
                    Assert.Contains(name, reached);
                }
            }
        }
    }

    /// <summary>
    /// A change of the settings file made outside the app is read again by the Rules list and by the Architecture screen, and a
    /// change of .editorconfig by the rules of .editorconfig, while the Architecture screen keeps what it read.
    /// </summary>
    [AvaloniaFact]
    public async Task EachScreenReadsItsFileAgainWhenTheFileChangesOutsideTheApp()
    {
        using(var shell = new ShellHost())
        {
            var rules = shell.Model.Rules;
            var architecture = shell.Model.Architecture;

            await Signals.FileRulesArrived(rules);
            Assert.Empty(architecture.Report.Modules);

            shell.Structure.Report = StructureSamples.Own();
            File.WriteAllText(Path.Combine(shell.RepositoryPath, "commitfence.json"), SettingsText.FourWithFirstTitled("Title changed outside"));
            var arrived = Signals.FileRulesArrived(rules);

            shell.FileChanges.Raise("commitfence.json");
            await arrived;
            Assert.Contains("Title changed outside", TitlesOf(rules));
            Assert.Equal(11, architecture.Report.Modules.Count);

            var report = architecture.Report;

            shell.Structure.Report = StructureSamples.Own(StructureSamples.Clean());
            arrived = Signals.FileRulesArrived(rules);
            shell.FileChanges.Raise(".editorconfig");
            await arrived;
            Assert.Same(report, architecture.Report);
        }
    }

    private static List<string> TitlesOf(RulesViewModel rules)
    {
        var titles = new List<string>();

        foreach(var item in rules.Items)
        {
            if(item is TeamRuleRowViewModel row)
                titles.Add(row.Title);
        }

        return titles;
    }

    private static bool IsShownScreenView(Control control)
    {
        if(control.Name == null)
            return false;

        return control.Name.EndsWith("Screen", StringComparison.Ordinal) && control.IsEffectivelyVisible && control.GetType().Name.EndsWith("View", StringComparison.Ordinal);
    }

    private static string NameOfFocusedControl(ViewHost host)
    {
        var focused = FocusedElement.In(host) as Control;

        if(focused == null)
            return null;

        return focused.Name;
    }
}