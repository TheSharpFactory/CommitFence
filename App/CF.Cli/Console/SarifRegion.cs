namespace CF.Cli.Console;

internal sealed record SarifRegion
{
    public SarifRegion(int startLine, int? startColumn)
    {
        StartLine = startLine;
        StartColumn = startColumn;
    }

    public int StartLine { get; }

    public int? StartColumn { get; }
}