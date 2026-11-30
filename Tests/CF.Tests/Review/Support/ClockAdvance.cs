using System;

namespace CF.Tests.Review.Support;

/// <summary>
/// Lets time pass on a fixed clock at the moment a test chooses, as the work of a review does.
/// </summary>
internal sealed class ClockAdvance
{
    private readonly FixedClock _clock;
    private readonly DateTimeOffset _to;

    public ClockAdvance(FixedClock clock, DateTimeOffset to)
    {
        _clock = clock;
        _to = to;
    }

    public void Run()
    {
        _clock.Now = _to;
    }
}