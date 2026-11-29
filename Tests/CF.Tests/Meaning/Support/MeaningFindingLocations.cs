using System.Collections.Generic;
using CF.Core.Collections;
using CF.Core.Findings;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// The places of findings as texts a test compares.
/// </summary>
internal static class MeaningFindingLocations
{
    public static List<string> OrderedLines(IReadOnlyList<Finding> findings)
    {
        var lines = new List<string>(findings.Count);

        foreach(var finding in findings)
        {
            lines.Add($"{finding.File}:{finding.Line}");
        }

        StableSort.Sort(lines, string.CompareOrdinal);

        return lines;
    }
}