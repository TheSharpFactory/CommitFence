using System;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// The record of the last look for gone repositories, in memory.
/// </summary>
internal sealed class MemoryCleanUpRecord : ICleanUpRecord
{
    public DateTime? LastRunUtc { get; set; }

    public void Save(DateTime ranUtc)
    {
        LastRunUtc = ranUtc;
    }
}