namespace CF.Tests.Review.Support;

/// <summary>
/// The rule, file and line where a finding is expected.
/// </summary>
internal sealed record ExpectedFindingLocation
{
    public ExpectedFindingLocation(string ruleId, string file, int? line)
    {
        RuleId = ruleId;
        File = file;
        Line = line;
    }

    public string RuleId { get; }

    public string File { get; }

    public int? Line { get; }
}