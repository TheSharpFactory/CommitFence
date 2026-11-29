using CF.Core.Review;

namespace CF.App.Tests.Support.Dashboard;

/// <summary>
/// How many reviews of one outcome a day of the chart draws. A record, so that two counts with the same values are equal.
/// </summary>
internal sealed record OutcomeCount
{
    public OutcomeCount(ReviewOutcome kind, int count)
    {
        Kind = kind;
        Count = count;
    }

    public ReviewOutcome Kind { get; }

    public int Count { get; }
}