namespace CF.Tests.Review.Support;

/// <summary>
/// One staged example file: its committed text, its staged text and an optional path, for <see cref="AnalysisReviewTests"/>.
/// </summary>
internal sealed class StagedExample
{
    public string Before { get; init; }

    public string After { get; init; }

    public string Path { get; init; }
}