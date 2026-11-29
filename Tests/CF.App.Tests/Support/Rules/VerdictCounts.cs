using CF.App.Rules.Page;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The three counts Try it shows: the pieces of the code that break the rule, that follow it, and that it does not cover. A
/// record, so that two with the same values are equal.
/// </summary>
internal sealed record VerdictCounts
{
    public VerdictCounts(int breaks, int follows, int notCovered)
    {
        Breaks = breaks;
        Follows = follows;
        NotCovered = notCovered;
    }

    public int Breaks { get; }

    public int Follows { get; }

    public int NotCovered { get; }

    public static VerdictCounts Of(TryItViewModel tryIt)
    {
        return new VerdictCounts(tryIt.Breaks, tryIt.Follows, tryIt.NotCovered);
    }
}