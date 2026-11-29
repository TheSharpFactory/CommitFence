using CF.Core.Findings;

namespace CF.Tests.Review.Support;

/// <summary>
/// The file, line, rule and severity reported for one finding in a whole-folder review.
/// </summary>
internal sealed record ExpectedFindingSummary
{
    public ExpectedFindingSummary(string file, int? line, string ruleId, Severity severity)
    {
        File = file;
        Line = line;
        RuleId = ruleId;
        Severity = severity;
    }

    public string File { get; }

    public int? Line { get; }

    public string RuleId { get; }

    public Severity Severity { get; }
}