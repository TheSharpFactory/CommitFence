using CF.Adapters.Git;
using CF.Core.Ports;
using CF.Core.Services;

namespace CF.Tests.Review.Support;

/// <summary>
/// Snapshot store, fix service, and repository location assembled for <see cref="FixServiceTests" />.
/// </summary>
internal sealed class FixServiceSetup
{
    public FixServiceSetup(GitSnapshotStore store, FixService service, RepositoryLocation location)
    {
        Store = store;
        Service = service;
        Location = location;
    }

    public GitSnapshotStore Store { get; }

    public FixService Service { get; }

    public RepositoryLocation Location { get; }
}