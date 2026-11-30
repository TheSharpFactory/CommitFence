namespace CF.Analysis.Facts;

/// <summary>
/// A const field named in the initializer of another const field: the second needs the first as a constant when it is
/// needed itself.
/// </summary>
internal sealed class ConstChain
{
    public ConstChain(string holder, string named)
    {
        Holder = holder;
        Named = named;
    }

    /// <summary>The key of the field whose initializer holds the name.</summary>
    public string Holder { get; }

    /// <summary>The key of the field that is named.</summary>
    public string Named { get; }
}