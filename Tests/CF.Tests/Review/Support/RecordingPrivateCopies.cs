using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// Private copies that remove nothing on disk: they answer the copies the test names and count how often they were asked.
/// </summary>
internal sealed class RecordingPrivateCopies : IPrivateCopies
{
    /// <summary>
    /// What the next look reports as removed: the tree folder of each copy and its repository.
    /// </summary>
    public Dictionary<string, RepositoryLocation> Gone { get; } = new Dictionary<string, RepositoryLocation>(System.StringComparer.Ordinal);

    /// <summary>
    /// How many times a look was asked for.
    /// </summary>
    public int Looks { get; private set; }

    public IReadOnlyDictionary<string, RepositoryLocation> RemoveGone()
    {
        Looks++;

        return Gone;
    }
}