using System;
using CF.Core.Ports;

namespace CF.App.Shell;

/// <summary>
/// The handler of last resort around the whole program. It works before the services exist: an error that ends the start (the
/// services could not be put together, the window could not open) is written to the crash log and the program ends with exit
/// code 1, since there is no window to keep. An error that ends the process on any thread is logged too.
/// </summary>
internal sealed class StartupGuard
{
    private readonly ICrashLog _log;

    public StartupGuard(ICrashLog log)
    {
        _log = log;
    }

    /// <summary>
    /// Runs the program inside the guard.
    /// </summary>
    /// <param name="args">The command line, handed to the program.</param>
    /// <param name="start">The program: it takes the command line and returns its exit code.</param>
    /// <returns>The exit code of the program, or 1 when an error nobody expected ended it.</returns>
    public int Run(string[] args, Func<string[], int> start)
    {
        AppDomain.CurrentDomain.UnhandledException += OnProcessError;

        try
        {
            return start(args);
        }
        catch(Exception exception)
        {
            var report = new ErrorReport(_log);

            Console.Error.WriteLine(report.Record(exception, "CommitFence could not start."));

            return 1;
        }
        finally
        {
            AppDomain.CurrentDomain.UnhandledException -= OnProcessError;
        }
    }

    private void OnProcessError(object sender, UnhandledExceptionEventArgs e)
    {
        if(e.ExceptionObject is Exception exception)
            _log.Write(exception);
    }
}