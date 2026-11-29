namespace CF.Core.Services;

/// <summary>Identifies the same line in a file across several exemptions.</summary>
internal readonly record struct ExemptionLine
{
    public ExemptionLine(string file, int line)
    {
        File = file;
        Line = line;
    }

    public string File { get; }

    public int Line { get; }
}