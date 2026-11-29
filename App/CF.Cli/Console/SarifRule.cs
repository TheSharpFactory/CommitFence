namespace CF.Cli.Console;

internal sealed record SarifRule
{
    public SarifRule(string id, SarifText shortDescription, SarifRuleProperties properties)
    {
        Id = id;
        ShortDescription = shortDescription;
        Properties = properties;
    }

    public string Id { get; }

    public SarifText ShortDescription { get; }

    public SarifRuleProperties Properties { get; }
}