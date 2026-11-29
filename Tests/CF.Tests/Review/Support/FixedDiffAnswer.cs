namespace CF.Tests.Review.Support;

/// <summary>
/// Returns one fixed unified diff text regardless of the compared tree identifiers.
/// </summary>
internal sealed class FixedDiffAnswer
{
    private readonly string _diff;

    public FixedDiffAnswer(string diff)
    {
        _diff = diff;
    }

    public string Answer(string before, string after)
    {
        return _diff;
    }
}