using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.Core.Review;

/// <summary>The syntax findings from one reading and the builds that use it.</summary>
internal sealed class ReadingFindings
{
    public ReadingFindings(IReadOnlyList<FileReading> builds, List<Finding> findings)
    {
        Builds = builds;
        Findings = findings;
    }

    public IReadOnlyList<FileReading> Builds { get; }

    public List<Finding> Findings { get; }
}