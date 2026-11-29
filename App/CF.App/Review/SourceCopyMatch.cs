namespace CF.App.Review;

internal readonly record struct SourceCopyMatch
{
    public SourceCopyMatch(SourceCopyMatchKind kind, int line = 0)
    {
        Kind = kind;
        Line = line;
    }

    public SourceCopyMatchKind Kind { get; init; }

    public int Line { get; init; }
}