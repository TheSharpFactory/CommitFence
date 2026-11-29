using System.Collections.Generic;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// One request to compile a unit, as the review made it.
/// </summary>
internal sealed record BuildCall
{
    public BuildCall(string project, string framework, string logPath, IReadOnlyList<string> letThrough)
    {
        Project = project;
        Framework = framework;
        LogPath = logPath;
        LetThrough = letThrough;
    }

    public string Project { get; }

    public string Framework { get; }

    public string LogPath { get; }

    public IReadOnlyList<string> LetThrough { get; }
}