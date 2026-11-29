using CF.Tests.Review.Support;

namespace CF.Tests.Rules.Support;

/// <summary>
/// One C# property reading test case for <see cref="RuleConditionsTests"/>.
/// </summary>
internal sealed class CSharpPropertyCase : INamedCase
{
    /// <summary>The short name describing what this case shows.</summary>
    public string Name { get; init; }

    /// <summary>The file name given to the C# reader.</summary>
    public string FileName { get; init; }

    /// <summary>The C# source text to read.</summary>
    public string Source { get; init; }

    /// <summary>The artifact type expected to contain the property.</summary>
    public string ArtifactType { get; init; }

    /// <summary>The name of the property to inspect.</summary>
    public string PropertyName { get; init; }

    /// <summary>The expected string representation of the property value.</summary>
    public string ExpectedValue { get; init; }
}