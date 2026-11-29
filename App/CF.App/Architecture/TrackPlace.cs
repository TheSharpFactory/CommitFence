namespace CF.App.Architecture;

/// <summary>
/// Where a line runs sideways in one gap between two rows: its track, counted from the top, and how many tracks the gap
/// holds.
/// </summary>
internal sealed class TrackPlace
{
    public TrackPlace(int track, int count)
    {
        Track = track;
        Count = count;
    }

    public int Track { get; }

    public int Count { get; }
}