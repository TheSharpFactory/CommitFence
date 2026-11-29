namespace CF.Cli.Console;

internal sealed record SarifRule(string Id, SarifText ShortDescription, SarifRuleProperties Properties);