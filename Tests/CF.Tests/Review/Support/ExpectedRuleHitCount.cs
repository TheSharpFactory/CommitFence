namespace CF.Tests.Review.Support;

/// <summary>
/// One expected rule hit count row in <see cref="ReviewHistoryTests" />.
/// </summary>
internal sealed record ExpectedRuleHitCount
{
    public ExpectedRuleHitCount(string id, long count)
    {
        Id = id;
        Count = count;
    }

    public string Id { get; }

    public long Count { get; }
}