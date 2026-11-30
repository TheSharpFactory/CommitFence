using System.Collections.Generic;

namespace CF.Core.Changes;

/// <summary>
/// What a whole review of a folder reads: what it is called, the tree of the commit that lists the files, the folder, and the files
/// the commit holds under it.
/// </summary>
internal sealed class WholeChangeSetRequest
{
    /// <summary>What is reviewed, as the result says it.</summary>
    public string Label { get; init; }

    /// <summary>The tree of the commit that lists the files.</summary>
    public string Tree { get; init; }

    /// <summary>The folder reviewed, from the top of the repository; empty for all of it.</summary>
    public string Folder { get; init; }

    /// <summary>The paths of the files under the folder, from the top of the repository.</summary>
    public IReadOnlyList<string> Paths { get; init; }
}