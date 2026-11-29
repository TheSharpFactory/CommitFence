using CF.Core.Rules;

namespace CF.Tests.Rules.Support;

/// <summary>
/// One strictness parsing test case for <see cref="StrictnessTests"/>.
/// </summary>
internal sealed class StrictnessReadCase
{
    public string Name { get; init; }

    public string Text { get; init; }

    public StrictnessPreset? ExpectedPreset { get; init; }

    public string ExpectedMessage { get; init; }

    public int Line { get; init; }

    public int Column { get; init; }
}