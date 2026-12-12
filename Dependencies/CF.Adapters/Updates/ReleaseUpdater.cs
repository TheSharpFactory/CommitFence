using System;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using CF.Core.Ports;
using CF.Core.Updates;

namespace CF.Adapters.Updates;

/// <summary>
/// Updates the program from the latest release on GitHub: the check, the download with its signature and checksum, the
/// swap of the files and the clean-up after it.
/// </summary>
public sealed class ReleaseUpdater : IUpdater
{
    private static readonly HttpClient _sharedHttp = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

    private readonly HttpClient _http;
    private readonly Uri _feed;
    private readonly InstallLocation _location;
    private readonly string _trustedKey;
    private readonly string _lightweightRuntime;

    /// <summary>
    /// Creates the updater of the running program, which is in the version the text names. The feed is GitHub's, or the
    /// address the variable COMMITFENCE_UPDATE_FEED gives.
    /// </summary>
    /// <param name="productVersion">The version of the running program, as the build wrote it.</param>
    public ReleaseUpdater(string productVersion)
        : this(new ReleaseUpdaterParts
        {
            Http = _sharedHttp,
            Feed = UpdateChecker.GetFeedUri(),
            CurrentVersion = ParseVersion(productVersion),
            Location = InstallLocation.Find(Environment.ProcessPath, InstallLocation.CurrentPlatform),
            TrustedKey = UpdateSignature.ReleaseKey,
            LightweightRuntime = LightweightEdition.FindRuntime()
        })
    {
    }

    internal ReleaseUpdater(ReleaseUpdaterParts parts)
    {
        _http = parts.Http;
        _feed = parts.Feed;
        CurrentVersion = parts.CurrentVersion;
        _location = parts.Location;
        _trustedKey = parts.TrustedKey;
        _lightweightRuntime = parts.LightweightRuntime;
    }

    /// <inheritdoc />
    public Version CurrentVersion { get; }

    /// <inheritdoc />
    public Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken)
    {
        return new UpdateChecker(_http, _feed, CurrentVersion, GetPackageName()).CheckAsync(cancellationToken);
    }

    /// <inheritdoc />
    public string FindProblem(ReleaseInfo release)
    {
        if(_location.Problem != null)
            return _location.Problem;

        if(release.CanInstall)
            return null;

        // the lightweight copy is never replaced by the standalone download, which is several times larger
        if(IsLightweight && release.PackageUri == null && release.PackageName != null)
            return $"Version {release.Version} has no {release.PackageName}, the lightweight download this copy is updated from.";

        return $"Version {release.Version} has no download the program can install by itself on this system.";
    }

    /// <inheritdoc />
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
        var installer = new UpdateInstaller(_http, request) { TrustedKey = _trustedKey };

        return installer.RunAsync();
    }

    /// <inheritdoc />
    public Task CleanUpAsync(int attempts)
    {
        if(_location.Problem != null)
            return Task.CompletedTask;

        return UpdateInstaller.CleanUpAsync(_location.Folder, attempts);
    }

    /// <inheritdoc />
    public ProcessStartInfo CreateStartInfo(string argument)
    {
        return _location.CreateStartInfo(argument);
    }

    /// <summary>
    /// The command line on its own that was built as the lightweight one. A lightweight copy put beside the app is
    /// updated with the app's download, like the folder it is in.
    /// </summary>
    private bool IsLightweight
    {
        get { return _lightweightRuntime != null && _location.Kind == PackageKind.CommandLine; }
    }

    /// <summary>
    /// The download for this folder: the lightweight one for the runtime the lightweight command line was built for
    /// (the runtime installed on the machine may name its system differently, as "ubuntu.24.04-x64"), otherwise the
    /// one for the system the program runs on.
    /// </summary>
    private string GetPackageName()
    {
        if(IsLightweight)
            return UpdateChecker.GetPackageName(_lightweightRuntime, PackageKind.LightweightCommandLine);

        return UpdateChecker.GetPackageName(RuntimeInformation.RuntimeIdentifier, _location.Kind);
    }

    private static Version ParseVersion(string text)
    {
        return UpdateChecker.TryParseVersion(text, out var version) ? version : new Version(0, 0, 0, 0);
    }
}