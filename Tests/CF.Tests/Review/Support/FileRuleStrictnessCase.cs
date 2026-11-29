using CF.Core.Findings;
using CF.Core.Review;

namespace CF.Tests.Review.Support;

/// <summary>
/// One strictness and compile-error mapping test case for <see cref="ReviewPolicyTests"/>.
/// </summary>
internal sealed class FileRuleStrictnessCase : INamedCase
{
    public string Name { get; init; }

    public string Preset { get; init; }

    public string Word { get; init; }

    public bool TeamRule { get; init; }

    public bool CompileError { get; init; }

    public ExitCode ExpectedCode { get; init; }

    public Severity? FileEffect { get; init; }
}