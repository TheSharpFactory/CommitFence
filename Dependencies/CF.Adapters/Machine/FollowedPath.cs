using CF.Core.Ports;

namespace CF.Adapters.Machine;

/// <summary>
/// Where a path below the folder ends once its links are followed, as the follower of links works it out.
/// </summary>
internal sealed class FollowedPath
{
    /// <summary>Whether the path passes through a link, and where that link ends.</summary>
    public LinkKind Kind { get; init; }

    /// <summary>The full path the path ends at; null when it does not end inside the folder.</summary>
    public string FullPath { get; init; }

    /// <summary>The full path of the first link on the way; null when there is none.</summary>
    public string Link { get; init; }

    /// <summary>Whether something is there at the end of the path.</summary>
    public bool Exists { get; init; }

    /// <summary>Why an entry on the way cannot be read, as the system says it; null when every entry could be read.</summary>
    public string ReadError { get; init; }

    /// <summary>Whether the answer comes from the limit on links followed one after another, and so depends on how many came before.</summary>
    public bool ByLimit { get; init; }
}