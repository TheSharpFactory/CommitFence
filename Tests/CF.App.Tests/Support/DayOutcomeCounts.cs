namespace CF.App.Tests.Support;

/// <summary>
/// The reviews of one day of the Dashboard's month, counted by how they ended: allowed, refused and incomplete.
/// </summary>
internal sealed class DayOutcomeCounts
{
    public int Allowed { get; init; }

    public int Refused { get; init; }

    public int Incomplete { get; init; }
}