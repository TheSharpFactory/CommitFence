using System.Collections.Generic;

namespace CF.Tests;

/// <summary>
/// Records file move targets during an update swap and fails on a designated entry name.
/// </summary>
internal sealed class MoveFailureRecorder
{
    private readonly string _failingName;
    private readonly List<string> _moved = new List<string>();

    public MoveFailureRecorder(string failingName)
    {
        _failingName = failingName;
    }

    public IReadOnlyList<string> Moved
    {
        get { return _moved; }
    }

    public bool ShouldFail(string name)
    {
        _moved.Add(name);
        return string.CompareOrdinal(name, _failingName) == 0;
    }
}