using System;
using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// The user's git settings in memory; every write is recorded.
/// </summary>
internal sealed class RecordingGitSettings : IUserGitSettings
{
    private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.Ordinal);

    public List<GitSettingWrite> Writes { get; } = new List<GitSettingWrite>();

    public string Read(string key)
    {
        return _values.TryGetValue(key, out var value) ? value : null;
    }

    public void Write(string key, string value)
    {
        Writes.Add(new GitSettingWrite(key, value));
        _values[key] = value;
    }
}