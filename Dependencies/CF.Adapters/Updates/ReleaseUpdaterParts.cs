using System;
using System.Net.Http;

namespace CF.Adapters.Updates;

/// <summary>
/// What a release updater is built from: the client that asks and downloads, the feed it asks, the version it replaces,
/// where the program is installed and the key the downloads must be signed with.
/// </summary>
internal sealed class ReleaseUpdaterParts
{
    public HttpClient Http { get; init; }

    public Uri Feed { get; init; }

    public Version CurrentVersion { get; init; }

    public InstallLocation Location { get; init; }

    public string TrustedKey { get; init; }
}