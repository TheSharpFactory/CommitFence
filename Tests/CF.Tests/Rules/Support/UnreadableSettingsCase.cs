using CF.Tests.Review.Support;

namespace CF.Tests.Rules.Support;

/// <summary>
/// One invalid settings JSON test case for <see cref="RulesTrialTests"/>.
/// </summary>
internal sealed class UnreadableSettingsCase : INamedCase
{
    public string Name { get; init; }

    public string Text { get; init; }

    public string Marker { get; init; }

    public string ExpectedMessage { get; init; }
}