namespace CF.Tests.Review.Support;

/// <summary>
/// One diff the fake git was asked for: the tree before and the tree after.
/// </summary>
internal sealed class TreeComparison
{
    public TreeComparison(string before, string after)
    {
        Before = before;
        After = after;
    }

    public string Before { get; }

    public string After { get; }
}