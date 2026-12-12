namespace CF.Core.Findings;

/// <summary>
/// What part of the change a review covered, and what became of it. It keeps an incomplete review from looking clean.
/// </summary>
public sealed class Coverage
{
    /// <summary>
    /// Creates a coverage entry.
    /// </summary>
    /// <param name="what">The project/framework or language name covered.</param>
    /// <param name="status">Whether it was reviewed, failed, or skipped.</param>
    /// <param name="reason">Why it was not reviewed, or empty when reviewed.</param>
    public Coverage(string what, CoverageStatus status, string reason)
        : this(what, status, reason, CoverageKind.File)
    {
    }

    /// <summary>
    /// Creates a coverage entry of the given kind.
    /// </summary>
    /// <param name="what">The project/framework or language name covered.</param>
    /// <param name="status">Whether it was reviewed, failed, or skipped.</param>
    /// <param name="reason">Why it was not reviewed, or empty when reviewed.</param>
    /// <param name="kind">Whether the entry covers source files or a build target.</param>
    public Coverage(string what, CoverageStatus status, string reason, CoverageKind kind)
    {
        What = what;
        Status = status;
        Reason = reason;
        Kind = kind;
    }

    /// <summary>
    /// What a rule entry starts its name with; the rest of the name is the id of the rule.
    /// </summary>
    public static string RuleNamePrefix { get; } = "rule ";

    /// <summary>
    /// The name a review gives the entry that says it could not tell which changes to review. It is a label of the report: a
    /// file may carry the same name, so the entry is told apart by <see cref="IsReviewScope" />, never by this name.
    /// </summary>
    public static string ReviewScope { get; } = "review scope";

    /// <summary>
    /// The part: a project and framework, or the files of a language.
    /// </summary>
    public string What { get; }

    /// <summary>
    /// Whether it was reviewed, failed or skipped.
    /// </summary>
    public CoverageStatus Status { get; }

    /// <summary>
    /// Why, when it was not reviewed; empty otherwise.
    /// </summary>
    public string Reason { get; }

    /// <summary>
    /// Whether the entry is about a source file or about a part of the build.
    /// </summary>
    public CoverageKind Kind { get; }

    /// <summary>
    /// Whether the entry says the review could not tell which changes to review, rather than naming a file. Only
    /// <see cref="ForReviewScope" /> makes such an entry; it keeps the name, the status and the kind the report always gave it.
    /// </summary>
    public bool IsReviewScope { get; private init; }

    /// <summary>
    /// Creates the failed entry of a review that could not tell which changes to review. It is named
    /// <see cref="ReviewScope" /> and is of the file kind, as reports have always written it, and it is marked
    /// <see cref="IsReviewScope" />.
    /// </summary>
    /// <param name="reason">Why the changes to review could not be told.</param>
    /// <returns>The failed entry, marked as the review's scope.</returns>
    public static Coverage ForReviewScope(string reason)
    {
        return new Coverage(ReviewScope, CoverageStatus.Failed, reason, CoverageKind.File)
        {
            IsReviewScope = true
        };
    }
}