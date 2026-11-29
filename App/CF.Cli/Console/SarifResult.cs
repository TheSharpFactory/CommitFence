using System.Collections.Generic;

namespace CF.Cli.Console;

internal sealed record SarifResult(
    string RuleId,
    int RuleIndex,
    string Level,
    SarifText Message,
    IReadOnlyList<SarifLocation> Locations,
    IReadOnlyList<SarifSuppression> Suppressions);