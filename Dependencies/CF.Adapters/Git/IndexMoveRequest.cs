using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.Adapters.Git;

/// <summary>
/// What moving the private copy from one tree to another needs: the repository, the environment that points git at the
/// private index and folder, the tree the copy holds now (nothing when it holds none) and the tree to move to.
/// </summary>
internal sealed class IndexMoveRequest
{
    public RepositoryLocation Repository { get; init; }

    public IReadOnlyDictionary<string, string> Environment { get; init; }

    public string Previous { get; init; }

    public string Tree { get; init; }

    public string TreeFolder { get; init; }

    public string IndexPath { get; init; }
}