namespace CF.Tests.Review.Support;

/// <summary>
/// One hook-initialization scenario for <see cref="SetupTests" />.
/// </summary>
internal sealed class InitHookCase : INamedCase
{
    public string Name { get; init; }

    public string HooksFolder { get; init; }

    public string Script { get; init; }

    public string Prefix { get; init; }

    public string Suffix { get; init; }

    public string Wrapper { get; init; }

    public string Reason { get; init; }
}