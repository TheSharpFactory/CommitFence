using System.Collections.Generic;

namespace CF.Tests.Review.Support;

/// <summary>
/// One contiguous run of removed and added lines inside a generated unified diff.
/// </summary>
internal sealed class UnifiedDiffHunk
{
    public UnifiedDiffHunk(int oldBefore, int newBefore)
    {
        OldBefore = oldBefore;
        NewBefore = newBefore;
    }

    public int OldBefore { get; }

    public int NewBefore { get; }

    public List<string> Removed { get; } = new List<string>();

    public List<string> Added { get; } = new List<string>();
}