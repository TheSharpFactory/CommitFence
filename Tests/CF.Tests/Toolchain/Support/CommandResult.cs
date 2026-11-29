using CF.Core.Review;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// What a command printed and the code it ended with.
/// </summary>
internal sealed record CommandResult(ExitCode ExitCode, string Output, string Error);