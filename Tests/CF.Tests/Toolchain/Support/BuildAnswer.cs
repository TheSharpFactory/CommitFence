namespace CF.Tests.Toolchain.Support;

/// <summary>
/// What the fake build answers: an exit code, and the text of the compiler's log when it writes one.
/// </summary>
internal sealed record BuildAnswer
{
    public BuildAnswer(int exitCode, string log, bool timedOut = false, string output = "")
    {
        ExitCode = exitCode;
        Log = log;
        TimedOut = timedOut;
        Output = output;
    }

    public int ExitCode { get; }

    public string Log { get; }

    public bool TimedOut { get; }

    public string Output { get; }
}