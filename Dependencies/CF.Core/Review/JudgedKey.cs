namespace CF.Core.Review;

/// <summary>Identifies a finding by its location, quoted line and rule definition.</summary>
internal readonly record struct JudgedKey
{
    public JudgedKey(FindingKey place, string quotedLine, string definition)
    {
        Place = place;
        QuotedLine = quotedLine;
        Definition = definition;
    }

    public FindingKey Place { get; }

    public string QuotedLine { get; }

    public string Definition { get; }
}