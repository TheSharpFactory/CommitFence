using System.Collections.Generic;
using CF.App.Rules.Page;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The counts Try it showed, one each time it showed an answer, in the order it showed them.
/// </summary>
internal sealed class ShownCounts
{
    private readonly TryItViewModel _tryIt;

    public ShownCounts(TryItViewModel tryIt)
    {
        _tryIt = tryIt;
    }

    public List<BreaksAndFollows> Seen { get; } = new List<BreaksAndFollows>();

    /// <summary>
    /// Notes the counts Try it shows now; given to its Shown event.
    /// </summary>
    public void Record()
    {
        Seen.Add(BreaksAndFollows.Of(_tryIt));
    }
}