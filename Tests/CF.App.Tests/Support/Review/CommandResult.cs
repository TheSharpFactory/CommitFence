using CF.Core.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// What a command of the command line answered: its exit code and everything it printed.
/// </summary>
internal sealed class CommandResult
{
    public CommandResult(ExitCode exitCode, string output)
    {
        ExitCode = exitCode;
        Output = output;
    }

    public ExitCode ExitCode { get; }

    public string Output { get; }
}