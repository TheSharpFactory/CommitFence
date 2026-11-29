using System.Threading;
using Xunit;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// A wait, off the interface's thread, until a semaphore is released or the test is cancelled.
/// </summary>
internal sealed class SemaphoreReleaseWait
{
    private readonly SemaphoreSlim _semaphore;

    public SemaphoreReleaseWait(SemaphoreSlim semaphore)
    {
        _semaphore = semaphore;
    }

    public void Run()
    {
        _semaphore.Wait(TestContext.Current.CancellationToken);
    }
}