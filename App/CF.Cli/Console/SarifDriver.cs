using System.Collections.Generic;

namespace CF.Cli.Console;

internal sealed record SarifDriver(string Name, string Version, IReadOnlyList<SarifRule> Rules);