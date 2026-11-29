using CF.Tests.Review.Support;

namespace CF.Tests.Rules.Support;

/// <summary>
/// One unavailable rule trial test case for <see cref="RulesTrialTests"/>.
/// </summary>
internal sealed class UnavailableTrialCase : INamedCase
{
    public string Name { get; init; }

    public string RuleId { get; init; }

    public string Code { get; init; }

    public string Expected { get; init; }
}