using System;

namespace CF.Core.Ports;

/// <summary>The state read from the private checkout and its index.</summary>
public sealed record PrivateCopyStatus
{
    /// <summary>
    /// Creates a private checkout status snapshot.
    /// </summary>
    /// <param name="state">How the checkout and index agree.</param>
    /// <param name="folder">The repository's data folder.</param>
    /// <param name="indexUpdatedAt">When the index file was last written, if known.</param>
    public PrivateCopyStatus(PrivateCopyState state, string folder, DateTimeOffset? indexUpdatedAt = null)
    {
        State = state;
        Folder = folder;
        IndexUpdatedAt = indexUpdatedAt;
    }

    /// <summary>How the checkout and index agree.</summary>
    public PrivateCopyState State { get; init; }

    /// <summary>The repository's data folder.</summary>
    public string Folder { get; init; }

    /// <summary>When the index file was last written, if known.</summary>
    public DateTimeOffset? IndexUpdatedAt { get; init; }
}