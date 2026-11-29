using System;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.Tests.Review.Support;

/// <summary>
/// Advances a fixed clock when the fake toolchain runs and returns a complete empty build result.
/// </summary>
internal sealed class TimedToolchainAnswer
{
    private readonly FixedClock _clock;
    private readonly DateTimeOffset _endedAt;

    public TimedToolchainAnswer(FixedClock clock, DateTimeOffset endedAt)
    {
        _clock = clock;
        _endedAt = endedAt;
    }

    public ToolchainResult Answer(ToolchainRequest request)
    {
        _clock.Now = _endedAt;
        return new ToolchainResult
        {
            Findings = Array.Empty<Finding>(),
            Coverage = Array.Empty<Coverage>(),
            Notes = Array.Empty<string>(),
            Meaning = FakeToolchain.CompleteAnswers(),
            Readings = Array.Empty<FileReading>(),
            RanBuild = true
        };
    }
}