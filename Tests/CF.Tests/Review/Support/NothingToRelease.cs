using System;

namespace CF.Tests.Review.Support;

internal sealed class NothingToRelease : IDisposable
{
    public void Dispose()
    {
    }
}