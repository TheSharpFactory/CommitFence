using CF.Core.Code;

namespace CF.Tests.Review.Support;

/// <summary>
/// One expected exemption row in <see cref="ExemptionTests" />.
/// </summary>
internal sealed record ExpectedExemptionRow
{
    public int Line { get; init; }

    public string RuleId { get; init; }

    public ExemptionForm Form { get; init; }

    public string Reason { get; init; }

    public bool IsFinding { get; init; }
}