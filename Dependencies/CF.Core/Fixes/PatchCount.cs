namespace CF.Core.Fixes;

/// <summary>
/// How many places a patch changes, and how many lines it adds and removes.
/// </summary>
internal sealed class PatchCount
{
    public PatchCount(int places, int added, int removed)
    {
        Places = places;
        Added = added;
        Removed = removed;
    }

    public int Places { get; }

    public int Added { get; }

    public int Removed { get; }
}