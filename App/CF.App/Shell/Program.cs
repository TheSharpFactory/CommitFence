using System;
using Avalonia;
using CF.Composition;

namespace CF.App.Shell;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var guard = new StartupGuard(CrashLogs.Create());

        return guard.Run(args, StartAvalonia);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
    }

    private static int StartAvalonia(string[] args)
    {
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }
}