using CF.Core.Findings;

namespace CF.Core.Review;

/// <summary>Identifies duplicate review coverage entries.</summary>
internal readonly record struct CoverageKey
{
    public CoverageKey(string what, CoverageStatus status, string reason, CoverageKind kind)
    {
        What = what;
        Status = status;
        Reason = reason;
        Kind = kind;
    }

    public string What { get; }

    public CoverageStatus Status { get; }

    public string Reason { get; }

    public CoverageKind Kind { get; }
}