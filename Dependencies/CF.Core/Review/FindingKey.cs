using CF.Core.Findings;

namespace CF.Core.Review;

/// <summary>Identifies the same finding in one tree.</summary>
internal readonly record struct FindingKey
{
    public FindingKey(Finding finding)
    {
        RuleId = finding.RuleId;
        File = finding.File;
        Line = finding.Line;
        Column = finding.Column;
        Message = finding.Message;
    }

    public string RuleId { get; }

    public string File { get; }

    public int? Line { get; }

    public int? Column { get; }

    public string Message { get; }
}