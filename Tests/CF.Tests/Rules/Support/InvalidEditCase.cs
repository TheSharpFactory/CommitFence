using CF.Tests.Review.Support;

namespace CF.Tests.Rules.Support;

/// <summary>
/// One invalid rule edit test case for <see cref="RulesEditingTests"/>.
/// </summary>
internal sealed class InvalidEditCase : INamedCase
{
    public string Name { get; init; }

    public string Command { get; init; }

    public string MustSay { get; init; }
}