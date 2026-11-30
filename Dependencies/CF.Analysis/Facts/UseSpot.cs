namespace CF.Analysis.Facts;

/// <summary>
/// One place where a target is used, as plain values: where it is, the simple name written there and what is known of the
/// call.
/// </summary>
internal sealed class UseSpot
{
    public UseSpot(int line, int column, UsePlace detail)
    {
        Line = line;
        Column = column;
        Detail = detail;
    }

    /// <summary>The line, counted from 1.</summary>
    public int Line { get; }

    /// <summary>The column, counted from 1.</summary>
    public int Column { get; }

    /// <summary>What is known of the occurrence: the written name, and whether and how it is a call.</summary>
    public UsePlace Detail { get; }
}