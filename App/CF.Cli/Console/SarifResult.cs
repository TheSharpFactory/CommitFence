using System.Collections.Generic;

namespace CF.Cli.Console;

/// <summary>
/// One finding of a SARIF run. The properties are written in the order they are declared, and one that is null is left
/// out.
/// </summary>
internal sealed class SarifResult
{
    public string RuleId { get; init; }

    public int RuleIndex { get; init; }

    public string Level { get; init; }

    public SarifText Message { get; init; }

    public IReadOnlyList<SarifLocation> Locations { get; init; }

    public IReadOnlyList<SarifSuppression> Suppressions { get; init; }
}