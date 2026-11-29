namespace CF.Core.Services;

/// <summary>The period's findings for a rule, with its current description if it still exists.</summary>
public sealed record StatsFindingCount
{
    /// <summary>Creates a stats finding count.</summary>
    /// <param name="id">The identifier of the rule.</param>
    /// <param name="count">The number of findings for the rule.</param>
    /// <param name="rule">The display information for the rule.</param>
    public StatsFindingCount(string id, long count, StatsRule rule)
    {
        Id = id;
        Count = count;
        Rule = rule;
    }

    /// <summary>The identifier of the rule.</summary>
    public string Id { get; init; }

    /// <summary>The number of findings for the rule.</summary>
    public long Count { get; init; }

    /// <summary>The display information for the rule.</summary>
    public StatsRule Rule { get; init; }
}