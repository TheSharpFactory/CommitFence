using System;
using CF.Core.Ports;

namespace CF.App.Tests.Support;

/// <summary>
/// The record of the last check for a newer release, in memory.
/// </summary>
internal sealed class MemoryCheckRecord : IUpdateCheckRecord
{
    public DateTime? LastCheckUtc { get; set; }

    public void Save(DateTime checkedUtc)
    {
        LastCheckUtc = checkedUtc;
    }
}