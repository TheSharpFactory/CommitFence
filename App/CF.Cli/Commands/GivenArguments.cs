using System;
using System.Collections.Generic;

namespace CF.Cli.Commands;

/// <summary>
/// What was given, before anyone says what it means.
/// </summary>
internal sealed class GivenArguments
{
    public HashSet<string> Options { get; } = new HashSet<string>(StringComparer.Ordinal);

    public Dictionary<string, string> Values { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public List<string> Plain { get; } = new List<string>();

    public bool PreCommit { get; set; }

    public string RemoteName { get; set; } = string.Empty;

    public string RemoteUrl { get; set; } = string.Empty;
}