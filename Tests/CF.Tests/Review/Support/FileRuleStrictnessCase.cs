using CF.Core.Review;

namespace CF.Tests.Review.Support;

/// <summary>
/// One case of <see cref="ReviewPolicyTests"/>: what a scripted build would say about a range, and the exit code the range review gives.
/// </summary>
internal sealed class FileRuleStrictnessCase : INamedCase
{
    public string Name { get; init; }

    public string Preset { get; init; }

    public string Word { get; init; }

    public bool TeamRule { get; init; }

    public bool CompileError { get; init; }

    public ExitCode ExpectedCode { get; init; }
}