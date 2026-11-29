using CF.Cli.Commands;
using CF.Core.Review;

namespace CF.Tests;

/// <summary>
/// Runs a CLI command on a background task without capturing a lambda.
/// </summary>
internal sealed class RunnerWork
{
    private readonly CommandRunner _runner;
    private readonly string[] _arguments;

    public RunnerWork(CommandRunner runner, string[] arguments)
    {
        _runner = runner;
        _arguments = arguments;
    }

    public ExitCode Run()
    {
        return _runner.Run(_arguments);
    }
}