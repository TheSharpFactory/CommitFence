namespace CF.Cli.Console;

internal sealed record SarifNotification
{
    public SarifNotification(string level, SarifText message)
    {
        Level = level;
        Message = message;
    }

    public string Level { get; }

    public SarifText Message { get; }
}