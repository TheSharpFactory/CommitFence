using CF.Core.Findings;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Identifies findings that report the same problem at the same place across target frameworks or projects.
/// </summary>
internal readonly record struct FindingMergeKey
{
    public FindingMergeKey(Finding finding)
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