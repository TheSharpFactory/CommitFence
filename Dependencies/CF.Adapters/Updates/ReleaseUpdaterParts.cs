using System;
using System.Net.Http;

namespace CF.Adapters.Updates;

/// <summary>
/// What a release updater is built from: the client that asks and downloads, the feed it asks, the version it replaces,
/// where the program is installed, the key the downloads must be signed with and, for the lightweight command line, the
/// runtime it was built for.
/// </summary>
internal sealed class ReleaseUpdaterParts
{
    public HttpClient Http { get; init; }

    public Uri Feed { get; init; }

    public Version CurrentVersion { get; init; }

    public InstallLocation Location { get; init; }

    public string TrustedKey { get; init; }

    /// <summary>
    /// The runtime identifier the lightweight command line was built for ("linux-x64"); null for every other build.
    /// </summary>
    public string LightweightRuntime { get; init; }
}