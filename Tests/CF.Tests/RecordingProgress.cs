using System;
using System.Collections.Generic;
using System.Threading;
using CF.Core.Updates;

namespace CF.Tests;

/// <summary>
/// Keeps every stage reported, synchronously (Progress&lt;T&gt; would post them later).
/// </summary>
internal sealed class RecordingProgress : IProgress<UpdateProgress>
{
    private readonly Lock _syncRoot = new Lock();

    public List<UpdateStage> Stages { get; } = new List<UpdateStage>();

    public void Report(UpdateProgress value)
    {
        lock(_syncRoot)
        {
            Stages.Add(value.Stage);
        }
    }
}