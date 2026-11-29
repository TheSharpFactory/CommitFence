using CF.App.Rules.Page;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// How many pieces of the code in Try it break the rule and how many follow it. A record, so that two with the same values are
/// equal.
/// </summary>
internal sealed record BreaksAndFollows
{
    public BreaksAndFollows(int breaks, int follows)
    {
        Breaks = breaks;
        Follows = follows;
    }

    public int Breaks { get; }

    public int Follows { get; }

    public static BreaksAndFollows Of(TryItViewModel tryIt)
    {
        return new BreaksAndFollows(tryIt.Breaks, tryIt.Follows);
    }
}