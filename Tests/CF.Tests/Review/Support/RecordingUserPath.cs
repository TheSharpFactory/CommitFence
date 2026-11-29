using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// A user PATH that can be changed, in memory; every folder added is recorded.
/// </summary>
internal sealed class RecordingUserPath : IUserPath
{
    private readonly List<string> _entries = new List<string>();

    public bool CanChange
    {
        get { return true; }
    }

    public List<string> Added { get; } = new List<string>();

    public bool Contains(string folder)
    {
        return _entries.Contains(folder, StringComparer.Ordinal);
    }

    public void Add(string folder)
    {
        Added.Add(folder);
        _entries.Add(folder);
    }
}