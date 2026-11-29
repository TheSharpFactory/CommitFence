using System;
using System.IO;
using CF.Cli.Commands;

namespace CF.Cli;

/// <summary>
/// Starts the command line. The exit code is the contract with the hook runner.
/// </summary>
internal static class Program
{
    private static string TraceVariable { get; } = "COMMITFENCE_TRACE";

    private static string TraceOn { get; } = "1";

    private static string ContinuousIntegrationVariable { get; } = "CI";

    private static int Main(string[] args)
    {
        var environment = CreateEnvironment();
        var exitCode = CliApplication.Run(args, environment);

        return (int)exitCode;
    }

    private static CommandEnvironment CreateEnvironment()
    {
        var showTrace = string.CompareOrdinal(Environment.GetEnvironmentVariable(TraceVariable), TraceOn) == 0;
        var currentFolder = Directory.GetCurrentDirectory();
        var programFolder = AppContext.BaseDirectory;
        var programPath = ProgramPath();
        var isTerminal = !System.Console.IsOutputRedirected && !System.Console.IsErrorRedirected;
        var inContinuousIntegration = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ContinuousIntegrationVariable));

        return new CommandEnvironment
        {
            CurrentFolder = currentFolder,
            ProgramFolder = programFolder,
            ProgramPath = programPath,
            Input = System.Console.In,
            Output = System.Console.Out,
            Error = System.Console.Error,
            ShowTrace = showTrace,
            IsTerminal = isTerminal,
            InContinuousIntegration = inContinuousIntegration
        };
    }

    private static string ProgramPath()
    {
        var path = Environment.ProcessPath;

        if(path == null)
            return string.Empty;

        return path;
    }
}