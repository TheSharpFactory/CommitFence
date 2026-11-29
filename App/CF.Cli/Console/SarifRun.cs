using System.Collections.Generic;

namespace CF.Cli.Console;

internal sealed record SarifRun(
    SarifTool Tool,
    IReadOnlyList<SarifInvocation> Invocations,
    IReadOnlyList<SarifResult> Results,
    SarifRunProperties Properties,
    IReadOnlyList<SarifVersionControl> VersionControlProvenance);