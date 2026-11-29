namespace CF.Cli.Console;

internal sealed record SarifText
{
    public SarifText(string text)
    {
        Text = text;
    }

    public string Text { get; }
}