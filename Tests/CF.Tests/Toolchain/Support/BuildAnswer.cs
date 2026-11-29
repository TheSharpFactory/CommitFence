namespace CF.Tests.Toolchain.Support;

/// <summary>
/// What the fake build answers: an exit code, and the text of the compiler's log when it writes one.
/// </summary>
internal sealed record BuildAnswer(int ExitCode, string Log, bool TimedOut = false, string Output = "");