using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CF.Tests.Review.Support;

/// <summary>
/// Holds the first of two reviews while it reads a file of the working folder, and records the files read, for the tests of
/// reviews that run at the same time.
/// </summary>
internal sealed class ConcurrentReviewProbe
{
    private readonly Lock _syncRoot = new Lock();
    private readonly TaskCompletionSource _firstIsReading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _letFirstGo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _sourceReads;

    public List<string> Events { get; } = new List<string>();

    public Task FirstIsReading
    {
        get { return _firstIsReading.Task; }
    }

    public void BeforeRead(string path)
    {
        if(!path.EndsWith("Core.cs", StringComparison.Ordinal) || Interlocked.Increment(ref _sourceReads) != 1)
            return;

        // the first review is about to read its file in the working folder: it waits here
        _firstIsReading.SetResult();
        _letFirstGo.Task.GetAwaiter().GetResult();
    }

    public void AfterRead(string path, string text)
    {
        if(path.EndsWith("Core.cs", StringComparison.Ordinal))
            Record("read:" + text.AsSpan().Slice(0, 9).Trim().ToString());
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