using System;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// A review lock that holds nothing: the test has one review at a time.
/// </summary>
internal sealed class NoReviewLock : IReviewLock
{
    public IDisposable Acquire(RepositoryLocation repository)
    {
        return new NothingToRelease();
    }
}