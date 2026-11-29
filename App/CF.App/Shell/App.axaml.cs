using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using CF.App.Parts;
using CF.Composition;

namespace CF.App.Shell;

internal sealed partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        ToolTipBehavior.Initialize();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            OpenWindow(desktop);

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// The program works on the folder it is started in, or on the one folder given as its argument.
    /// </summary>
    private static string FolderToWorkOn(string[] arguments)
    {
        if(arguments != null && arguments.Length > 0)
            return arguments[0];

        return Environment.CurrentDirectory;
    }

    /// <summary>
    /// Puts the services together and opens the window. The crash log comes first and stands alone, so that an error while the
    /// services are put together is written to it by the program's last handler.
    /// </summary>
    private static void OpenWindow(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var report = new ErrorReport(CrashLogs.Create());

        UnexpectedErrors.Report = report;

        var services = CompositionRoot.Create();

        Motion.ReducedOnThisMachine = services.Machine.ReduceMotion;

        var model = new MainWindowViewModel(services, FolderToWorkOn(desktop.Args), Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
        var window = new MainWindow
        {
            DataContext = model
        };
        var guard = new ErrorGuard(report, model.ErrorNotice);

        guard.Install();
        window.Closed += new ModelDisposal(model).OnClosed;
        desktop.MainWindow = window;

        // what repositories that no longer exist left in the data folder: in the background, so the window never waits
        _ = Task.Run(services.CleanUp.RemoveGoneCopiesIfDue);
    }
}