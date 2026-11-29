namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// One line and column position in a source file, used as a lookup key by location.
/// </summary>
internal readonly record struct LineColumn
{
    public LineColumn(int line, int column)
    {
        Line = line;
        Column = column;
    }

    public int Line { get; }

    public int Column { get; }
}