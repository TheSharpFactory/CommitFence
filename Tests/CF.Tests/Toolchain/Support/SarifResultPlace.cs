namespace CF.Tests.Toolchain.Support;

/// <summary>
/// Where a result of a written log stands: the file by its full path, the line and the column, and whether the source
/// suppresses the result there.
/// </summary>
internal sealed class SarifResultPlace
{
    public SarifResultPlace(string fullPath, int line, int column)
    {
        FullPath = fullPath;
        Line = line;
        Column = column;
    }

    /// <summary>The full path of the file.</summary>
    public string FullPath { get; }

    /// <summary>The line, counted from 1.</summary>
    public int Line { get; }

    /// <summary>The column, counted from 1.</summary>
    public int Column { get; }

    /// <summary>Whether the source suppresses the result, as a pragma or an attribute does.</summary>
    public bool Suppressed { get; init; }
}