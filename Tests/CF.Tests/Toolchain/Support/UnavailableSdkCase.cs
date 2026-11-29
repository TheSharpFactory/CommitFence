using CF.Tests.Review.Support;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// One way the SDK is not available, and what the review must and must not say.
/// </summary>
internal sealed class UnavailableSdkCase : INamedCase
{
    public string Name { get; init; }

    public int ExitCode { get; init; }

    public string Error { get; init; }

    public string MustSay { get; init; }

    public string MustNotSay { get; init; }
}