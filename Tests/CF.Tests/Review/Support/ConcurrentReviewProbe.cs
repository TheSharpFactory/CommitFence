using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CF.Tests.Review.Support;

/// <summary>
/// Coordinates and records file reads, tree moves, and lock contention for concurrent review tests.
/// </summary>
internal sealed class ConcurrentReviewProbe
{
    private readonly Lock _syncRoot = new Lock();
    private readonly TaskCompletionSource _firstIsReading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _secondIsWaiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _letFirstGo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _sourceReads;

    public List<string> Events { get; } = new List<string>();

    public Task FirstIsReading
    {
        get { return _firstIsReading.Task; }
    }

    public Task SecondIsWaiting
    {
        get { return _secondIsWaiting.Task; }
    }

    public Thread SecondThread { get; private set; }

    public void BeforeRead(string path)
    {
        if(!path.EndsWith("Core.cs", StringComparison.Ordinal) || Interlocked.Increment(ref _sourceReads) != 1)
            return;

        // the first review has its tree in the private copy and is about to read it: it waits here
        _firstIsReading.SetResult();
        _letFirstGo.Task.GetAwaiter().GetResult();
    }

    public void AfterRead(string path, string text)
    {
        if(path.EndsWith("Core.cs", StringComparison.Ordinal))
            Record("read:" + text.AsSpan().Slice(0, 9).Trim().ToString());
    }

    public void OnTreeMoved(string tree)
    {
        Record("move:" + (string.CompareOrdinal(tree, FakeGit.TreeIdOf("headA")) == 0 ? "A" : "B"));
    }

    public void OnLockAsked(int count)
    {
        if(count != 2)
            return;

        SecondThread = Thread.CurrentThread;
        Record("asked:B");
        _secondIsWaiting.SetResult();
    }

    public void ReleaseFirst()
    {
        _letFirstGo.SetResult();
    }

    private void Record(string text)
    {
        lock(_syncRoot)
        {
            Events.Add(text);
        }
    }
}