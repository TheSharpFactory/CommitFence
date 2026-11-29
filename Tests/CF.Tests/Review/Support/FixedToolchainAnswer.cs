using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.Tests.Review.Support;

/// <summary>
/// Returns a fixed set of findings and meaning answers from a fake toolchain run.
/// </summary>
internal sealed class FixedToolchainAnswer
{
    private readonly IReadOnlyList<Finding> _findings;
    private readonly MeaningAnswers _meaning;

    public FixedToolchainAnswer(IReadOnlyList<Finding> findings, MeaningAnswers meaning)
    {
        _findings = findings;
        _meaning = meaning;
    }

    public ToolchainResult Answer(ToolchainRequest request)
    {
        return new ToolchainResult
        {
            Findings = _findings,
            Coverage = new List<Coverage>(),
            Notes = new List<string>(),
            Meaning = _meaning,
            Readings = new List<FileReading>()
        };
    }
}