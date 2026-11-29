namespace CF.Core.Review;

/// <summary>Identifies the same syntax finding across different readings of a file.</summary>
internal readonly record struct ReadingFindingKey
{
    public ReadingFindingKey(string ruleId, int? line, int? column, string message)
    {
        RuleId = ruleId;
        Line = line;
        Column = column;
        Message = message;
    }

    public string RuleId { get; }

    public int? Line { get; }

    public int? Column { get; }

    public string Message { get; }
}