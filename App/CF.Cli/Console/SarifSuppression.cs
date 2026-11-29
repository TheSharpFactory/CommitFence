namespace CF.Cli.Console;

internal sealed record SarifSuppression
{
    public SarifSuppression(string kind, string status, string justification, SarifLocation location)
    {
        Kind = kind;
        Status = status;
        Justification = justification;
        Location = location;
    }

    public string Kind { get; }

    public string Status { get; }

    public string Justification { get; }

    public SarifLocation Location { get; }
}