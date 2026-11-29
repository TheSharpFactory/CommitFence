using CF.Core.Findings;

namespace CF.Core.Review;

/// <summary>A finding the review set aside, with the allow comment that covered it.</summary>
public sealed record ExemptedFinding
{
    /// <summary>Records a finding and the comment that exempted it.</summary>
    /// <param name="finding">The exempted finding.</param>
    /// <param name="commentLine">The line of the allow comment, counted from 1.</param>
    /// <param name="reason">The reason written in the allow comment.</param>
    public ExemptedFinding(Finding finding, int commentLine, string reason)
    {
        Finding = finding;
        CommentLine = commentLine;
        Reason = reason;
    }

    /// <summary>The finding set aside by the review.</summary>
    public Finding Finding { get; init; }

    /// <summary>The line of the allow comment, counted from 1.</summary>
    public int CommentLine { get; init; }

    /// <summary>The reason written in the allow comment.</summary>
    public string Reason { get; init; }
}