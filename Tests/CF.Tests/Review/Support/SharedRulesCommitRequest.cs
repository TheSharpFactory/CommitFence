namespace CF.Tests.Review.Support;

/// <summary>
/// Inputs for adding a commit in <see cref="SharedRulesReviewTests" />.
/// </summary>
internal sealed class SharedRulesCommitRequest
{
    public string Name { get; init; }

    public string Settings { get; init; }

    public bool InTree { get; init; }

    public string Method { get; init; }

    public string SharedText { get; init; }
}