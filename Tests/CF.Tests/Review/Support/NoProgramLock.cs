using System;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// The lock that keeps an update waiting for a review, replaced by one that holds nothing.
/// </summary>
internal sealed class NoProgramLock : IProgramLock
{
    public IDisposable HoldForReview()
    {
        return new NothingToRelease();
    }
}