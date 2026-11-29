using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.Core.Review;

/// <summary>A finding as first reported and the builds for each occurrence of it.</summary>
internal sealed class ReadingFindingGroup
{
    public ReadingFindingGroup(Finding finding)
    {
        Finding = finding;
    }

    public Finding Finding { get; }

    public List<FileReading> Holders { get; } = new List<FileReading>();
}