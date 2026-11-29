namespace CF.Cli.Console;

internal sealed record SarifSuppression(string Kind, string Status, string Justification, SarifLocation Location);