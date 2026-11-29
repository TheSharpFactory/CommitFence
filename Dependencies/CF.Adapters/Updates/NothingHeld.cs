using System;

namespace CF.Adapters.Updates;

/// <summary>
/// A lock that holds nothing, for a folder that has no lock file.
/// </summary>
internal sealed class NothingHeld : IDisposable
{
    public void Dispose()
    {
    }
}