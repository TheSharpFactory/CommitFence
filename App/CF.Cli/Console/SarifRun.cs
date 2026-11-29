using System.Collections.Generic;

namespace CF.Cli.Console;

/// <summary>
/// The one run of a SARIF log: the tool, how it ran, its results and the review's own properties. The properties are
/// written in the order they are declared, and one that is null is left out.
/// </summary>
internal sealed class SarifRun
{
    public SarifTool Tool { get; init; }

    public IReadOnlyList<SarifInvocation> Invocations { get; init; }

    public IReadOnlyList<SarifResult> Results { get; init; }

    public SarifRunProperties Properties { get; init; }

    public IReadOnlyList<SarifVersionControl> VersionControlProvenance { get; init; }
}