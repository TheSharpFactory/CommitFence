using System;
using System.Threading.Tasks;
using Avalonia.Styling;
using CF.App.Architecture;
using CF.App.Shell;
using CF.App.Tests.Support.Screens;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>Captures each Architecture state with the application's shell and shared frame.</summary>
internal static class ArchitecturePictures
{
    public static Task SaveAsync(string folder, string theme)
    {
        using(var shell = new ShellHost(new ShellHostParts { RepositoryName = "CommitFence" }))
        {
            shell.Structure.Report = StructureSamples.Own();
            shell.Model.CurrentScreen = Screen.Architecture;
            var model = shell.Model.Architecture;

            model.Choose("core-review");
            var window = new MainWindow
            {
                DataContext = shell.Model,
                Width = 1440,
                Height = 900,
                RequestedThemeVariant = ThemeVariant.Dark
            };

            using(var host = new ViewHost(window))
            {
                var view = host.Find<ArchitectureView>(ShownControl.Matches);

                host.Save(folder, $"architecture-{theme}-1440.png");
                view.Mode.SelectedIndex = 1;
                window.Height = 1000;
                host.Save(folder, $"architecture-table-{theme}-1440.png");
                view.Mode.SelectedIndex = 0;

                window.Width = 760;
                window.Height = 1000;
                host.Save(folder, $"architecture-{theme}-760.png");
                view.OpenModuleSwitcher();
                host.Save(folder, $"architecture-switch-{theme}-760.png");
                view.PickerPopup.IsOpen = false;

                shell.Structure.Report = StructureSamples.Large();
                model.AgainCommand.Execute(null);
                model.Choose("invoicing-app");
                window.Width = 1440;
                window.Height = 900;
                host.Save(folder, $"architecture-large-{theme}-1440.png");
                window.Width = 760;
                window.Height = 1100;
                host.Save(folder, $"architecture-large-{theme}-760.png");
                view.Mode.SelectedIndex = 1;
                window.Width = 1440;
                window.Height = 1240;
                host.Save(folder, $"architecture-largetable-{theme}-1440.png");

                shell.Structure.Report = FakeStructureService.Build(Array.Empty<StructureModuleReport>(), Array.Empty<StructureDirection>());
                model.AgainCommand.Execute(null);
                window.Height = 900;
                host.Save(folder, $"architecture-empty-{theme}-1440.png");
            }
        }

        return Task.CompletedTask;
    }
}