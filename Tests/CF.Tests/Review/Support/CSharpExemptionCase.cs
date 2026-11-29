using CF.Core.Code;

namespace CF.Tests.Review.Support;

/// <summary>
/// One C# exemption parsing test case for <see cref="ReviewPolicyTests"/>.
/// </summary>
internal sealed class CSharpExemptionCase : INamedCase
{
    public string Name { get; init; }

    public string Source { get; init; }

    public int Line { get; init; }

    public string RuleId { get; init; }

    public ExemptionForm Form { get; init; }

    public string Reason { get; init; }

    public int Count { get; init; }
}