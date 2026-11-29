using System;
using CF.Core.Ports;

namespace CF.Tests;

/// <summary>
/// The record of the last check, in memory.
/// </summary>
internal sealed class MemoryCheckRecord : IUpdateCheckRecord
{
    public DateTime? LastCheckUtc { get; set; }

    public void Save(DateTime checkedUtc)
    {
        LastCheckUtc = checkedUtc;
    }
}