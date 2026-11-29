namespace CF.App.Architecture;

// Where a line over the row stands: its place among the lines of its side (the chosen module's port), among the lines
// that end at the same partner (the partner's port), and its height.
internal sealed record Bracket
{
    public Bracket(SameRowUse use, int port, int partnerPort)
    {
        Use = use;
        Port = port;
        PartnerPort = partnerPort;
    }

    public SameRowUse Use { get; init; }

    public int Port { get; init; }

    public int PartnerPort { get; init; }
}