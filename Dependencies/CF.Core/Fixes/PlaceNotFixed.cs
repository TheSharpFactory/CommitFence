namespace CF.Core.Fixes;

/// <summary>
/// A place a fix looked at and left as it was, with the reason in plain words.
/// </summary>
public sealed class PlaceNotFixed
{
    /// <summary>
    /// Creates the answer for a place that was not fixed.
    /// </summary>
    /// <param name="line">The line of the place, counted from 1 in the original text.</param>
    /// <param name="column">The column of the place, counted from 1.</param>
    /// <param name="reason">Why the place was not fixed, in plain words.</param>
    public PlaceNotFixed(int line, int column, string reason)
    {
        Line = line;
        Column = column;
        Reason = reason;
    }

    /// <summary>
    /// The line of the place, counted from 1 in the original text.
    /// </summary>
    public int Line { get; }

    /// <summary>
    /// The column of the place, counted from 1.
    /// </summary>
    public int Column { get; }

    /// <summary>
    /// Why the place was not fixed, in plain words.
    /// </summary>
    public string Reason { get; }
}