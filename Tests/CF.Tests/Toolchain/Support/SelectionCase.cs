using CF.Tests.Review.Support;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// One set of changes, and the units the selector must review, build only and name as of concern.
/// </summary>
internal sealed class SelectionCase : INamedCase
{
    public string Name { get; init; }

    public bool IsWholeReview { get; init; }

    public string Changes { get; init; }

    public string Reviewed { get; init; }

    public string BuiltOnly { get; init; }

    public string Concerns { get; init; }
}