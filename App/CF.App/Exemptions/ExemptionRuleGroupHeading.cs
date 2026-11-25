namespace CF.App.Exemptions;

internal sealed record ExemptionRuleGroupHeading(string Title, string CountText, bool IsCustom, bool FollowsGroup)
{
    public string SpokenName
    {
        get { return $"{Title}, {CountText}"; }
    }
}
