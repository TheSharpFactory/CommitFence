using System;
using System.Threading;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// A review lock that says when someone asks for it, then asks the lock it stands in front of.
/// </summary>
internal sealed class ProbedReviewLock : IReviewLock
{
    private readonly IReviewLock _inner;
    private readonly Action<int> _asked;
    private int _askedCount;

    public ProbedReviewLock(IReviewLock inner, Action<int> asked)
    {
        _inner = inner;
        _asked = asked;
    }

    public IDisposable Acquire(RepositoryLocation repository)
    {
        _asked(Interlocked.Increment(ref _askedCount));
        return _inner.Acquire(repository);
    }
}