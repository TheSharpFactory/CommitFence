using System.Collections.Generic;

namespace CF.Core.Services;

/// <summary>The files of a language that a path pattern names, as the last commit holds them.</summary>
public sealed record PathMatches
{
    /// <summary>Creates a path matches.</summary>
    /// <param name="files">The matching paths relative to the repository, in Git order.</param>
    public PathMatches(IReadOnlyList<string> files)
    {
        Files = files;
    }

    /// <summary>The matching paths relative to the repository, in Git order.</summary>
    public IReadOnlyList<string> Files { get; init; }

    /// <summary>How many files match.</summary>
    public int Count
    {
        get { return Files.Count; }
    }
}