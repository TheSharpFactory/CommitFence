using CF.Core.Review;

namespace CF.Tests.Review.Support;

/// <summary>
/// One hook settings validation case for <see cref="HookReviewTests" />.
/// </summary>
internal sealed class HookSettingsReviewCase : INamedCase
{
    public string Name { get; init; }

    public string Settings { get; init; }

    public string Change { get; init; }

    public ExitCode ExpectedExit { get; init; }

    public string ExpectedText { get; init; }
}