using System;
using CF.Core.Review;

namespace CF.Tests.Review.Support;

/// <summary>
/// What a command printed and how it ended.
/// </summary>
internal sealed record CommandOutcome
{
    public CommandOutcome(ExitCode exitCode, string output, string error)
    {
        ExitCode = exitCode;
        Output = output;
        Error = error;
    }

    public ExitCode ExitCode { get; }

    public string Output { get; }

    public string Error { get; }

    public string Text
    {
        get { return Output + Environment.NewLine + Error; }
    }
}