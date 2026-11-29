using CF.Tests.Review.Support;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// One way a build leaves no evidence that can be used, and what the review must say about it.
/// </summary>
internal sealed class MissingEvidenceCase : INamedCase
{
    public string Name { get; init; }

    public bool TimedOut { get; init; }

    public string Output { get; init; }

    public string MustSay { get; init; }

    public string MustAlsoSay { get; init; }

    public bool ForeignRoot { get; init; }
}