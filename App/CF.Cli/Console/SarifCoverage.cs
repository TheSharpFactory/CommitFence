using System.Collections.Generic;

namespace CF.Cli.Console;

/// <summary>How much was judged: the count of what was reviewed, then every entry that was not, or that is the build.</summary>
internal sealed record SarifCoverage
{
    public SarifCoverage(int reviewed, IReadOnlyList<SarifCoverageEntry> entries)
    {
        Reviewed = reviewed;
        Entries = entries;
    }

    public int Reviewed { get; }

    public IReadOnlyList<SarifCoverageEntry> Entries { get; }
}