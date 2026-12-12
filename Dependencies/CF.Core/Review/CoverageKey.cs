using CF.Core.Findings;

namespace CF.Core.Review;

/// <summary>Identifies duplicate review coverage entries. The failure of the review's scope and a file of the same name are two.</summary>
internal readonly record struct CoverageKey
{
    public CoverageKey(Coverage entry)
    {
        What = entry.What;
        Status = entry.Status;
        Reason = entry.Reason;
        Kind = entry.Kind;
        IsReviewScope = entry.IsReviewScope;
    }

    public string What { get; }

    public CoverageStatus Status { get; }

    public string Reason { get; }

    public CoverageKind Kind { get; }

    public bool IsReviewScope { get; }
}