using CF.Core.Review;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// What a command printed and the code it ended with.
/// </summary>
internal sealed record CommandResult
{
    public CommandResult(ExitCode exitCode, string output, string error)
    {
        ExitCode = exitCode;
        Output = output;
        Error = error;
    }

    public ExitCode ExitCode { get; }

    public string Output { get; }

    public string Error { get; }
}