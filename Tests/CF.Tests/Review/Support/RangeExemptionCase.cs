namespace CF.Tests.Review.Support;

/// <summary>
/// One range exemption test case for <see cref="ReviewPolicyTests"/>.
/// </summary>
internal sealed class RangeExemptionCase : INamedCase
{
    public string Name { get; init; }

    public string BeforeLine { get; init; }

    public string AfterLine { get; init; }

    public string BadIf { get; init; }

    public bool Exempted { get; init; }

    public bool MissingReason { get; init; }
}