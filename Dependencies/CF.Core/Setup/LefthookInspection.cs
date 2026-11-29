namespace CF.Core.Setup;

/// <summary>
/// What a lefthook configuration says about CommitFence's pre-push entry: whether it has the entry,
/// and the indent of its jobs when the hook lists jobs.
/// </summary>
internal sealed class LefthookInspection
{
    public LefthookInspection(bool hasEntry, int? jobIndent)
    {
        HasEntry = hasEntry;
        JobIndent = jobIndent;
    }

    public bool HasEntry { get; }

    public int? JobIndent { get; }
}