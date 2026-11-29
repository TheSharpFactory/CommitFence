namespace CF.Cli.Console;

internal sealed record SarifCoverageEntry
{
    public SarifCoverageEntry(string what, string kind, string status, string reason)
    {
        What = what;
        Kind = kind;
        Status = status;
        Reason = reason;
    }

    public string What { get; }

    public string Kind { get; }

    public string Status { get; }

    public string Reason { get; }
}