using System;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CF.Adapters.Updates;
using CF.Core.Ports;
using CF.Core.Updates;

namespace CF.Tests;

/// <summary>
/// The real checker and the real installer over a feed in a folder, as <see cref="ReleaseUpdater" /> puts them together, with one
/// difference: the test names the package (its format too), where the updater takes the one for the system it runs on.
/// </summary>
internal sealed class FeedUpdater : IUpdater
{
    private readonly HttpClient _http;
    private readonly string _packageName;
    private readonly InstallLocation _location;
    private readonly string _trustedKey;

    public FeedUpdater(LocalFeed feed, string packageName, InstallLocation location, string trustedKey = null)
    {
        _http = feed.CreateClient();
        _packageName = packageName;
        _location = location;
        _trustedKey = trustedKey == null ? TestSigning.PublicKey : trustedKey;
    }

    public Version CurrentVersion { get; } = new Version(1, 0, 0, 0);

    public Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken)
    {
        return new UpdateChecker(_http, LocalFeed.FeedUri, CurrentVersion, _packageName).CheckAsync(cancellationToken);
    }

    public string FindProblem(ReleaseInfo release)
    {
        return release.CanInstall ? null : "No download the program can install by itself.";
    }

    public Task InstallAsync(ReleaseInfo release, IProgress<UpdateProgress> progress, UpdateCancellation cancellation)
    {
        var request = new UpdateInstallRequest
        {
            Release = release,
            Location = _location,
            CurrentVersion = CurrentVersion,
            Progress = progress,
            Cancellation = cancellation
        };

        return new UpdateInstaller(_http, request) { TrustedKey = _trustedKey }.RunAsync();
    }

    public Task CleanUpAsync(int attempts)
    {
        return UpdateInstaller.CleanUpAsync(_location.Folder, attempts);
    }

    public ProcessStartInfo CreateStartInfo(string argument)
    {
        return _location.CreateStartInfo(argument);
    }
}