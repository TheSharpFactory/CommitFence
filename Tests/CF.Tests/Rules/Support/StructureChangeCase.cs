using CF.Tests.Review.Support;

namespace CF.Tests.Rules.Support;

/// <summary>
/// One structure editing test case for <see cref="StructureEditingTests"/>.
/// </summary>
internal sealed class StructureChangeCase : INamedCase
{
    public string Name { get; init; }

    public string Action { get; init; }

    public string ModuleName { get; init; }

    public string Value { get; init; }

    public string ExpectedNames { get; init; }

    public string ExpectedParts { get; init; }

    public string ExpectedDirections { get; init; }
}