using System.Collections.Generic;

namespace CF.Core.Changes;

/// <summary>
/// What a whole review of a folder reads: what it is called, the commit and its tree, the folder, and the files the commit
/// holds under it.
/// </summary>
internal sealed class WholeChangeSetRequest
{
    /// <summary>What is reviewed, as the result says it.</summary>
    public string Label { get; init; }

    /// <summary>The full id of the commit the files are read from.</summary>
    public string Commit { get; init; }

    /// <summary>The tree of that commit.</summary>
    public string Tree { get; init; }

    /// <summary>The folder reviewed, from the top of the repository; empty for all of it.</summary>
    public string Folder { get; init; }

    /// <summary>The paths of the files under the folder, from the top of the repository.</summary>
    public IReadOnlyList<string> Paths { get; init; }
}