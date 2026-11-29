using CF.Tests.Review.Support;

namespace CF.Tests.Rules.Support;

/// <summary>
/// One rule trial test case for <see cref="RulesTrialTests"/>.
/// </summary>
internal sealed class RuleTrialCase : INamedCase
{
    public string Name { get; init; }

    public bool FromFile { get; init; }

    public string Code { get; init; }

    public string Expected { get; init; }
}