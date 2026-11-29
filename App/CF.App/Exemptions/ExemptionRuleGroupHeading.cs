namespace CF.App.Exemptions;

internal sealed record ExemptionRuleGroupHeading
{
    public ExemptionRuleGroupHeading(string title, string countText, ExemptionRuleSource source, bool followsGroup)
    {
        Title = title;
        CountText = countText;
        Source = source;
        FollowsGroup = followsGroup;
    }

    public string Title { get; }

    public string CountText { get; }

    public ExemptionRuleSource Source { get; }

    public bool FollowsGroup { get; }

    public bool IsCustom
    {
        get { return Source == ExemptionRuleSource.Custom; }
    }

    public bool IsFromFile
    {
        get { return Source == ExemptionRuleSource.File; }
    }

    public string SpokenName
    {
        get { return $"{Title}, {CountText}"; }
    }
}