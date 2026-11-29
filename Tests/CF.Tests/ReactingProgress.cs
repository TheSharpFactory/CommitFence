using System;
using CF.Core.Updates;

namespace CF.Tests;

/// <summary>
/// Reports each stage to a function the test gives, on the thread that installs and before the installer goes on: the test can
/// cancel at the very moment it chooses, with no waiting on time.
/// </summary>
internal sealed class ReactingProgress : IProgress<UpdateProgress>
{
    private readonly Action<UpdateProgress> _react;

    public ReactingProgress(Action<UpdateProgress> react)
    {
        _react = react;
    }

    public void Report(UpdateProgress value)
    {
        _react(value);
    }
}