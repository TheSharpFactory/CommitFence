using System;
using CF.Core.Ports;

namespace CF.App.Tests.Support;

/// <summary>
/// A clock that stands where the test puts it.
/// </summary>
internal sealed class FixedClock : IClock
{
    public FixedClock(DateTimeOffset now)
    {
        Now = now;
    }

    public DateTimeOffset Now { get; set; }

    /// <inheritdoc />
    public DateTimeOffset ToLocalTime(DateTimeOffset instant)
    {
        return instant.ToOffset(Now.Offset);
    }
}