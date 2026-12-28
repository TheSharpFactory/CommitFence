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
    /// <summary>
    /// The runtimeconfig value that holds the runtime identifier the program was built for.
    /// </summary>
    private static string RuntimeIdentifierName { get; } = "CommitFence.RuntimeIdentifier";

    private static readonly HttpClient _sharedHttp = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

    private readonly HttpClient _http;
    private readonly Uri _feed;
    private readonly InstallLocation _location;
    private readonly string _trustedKey;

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
            TrustedKey = UpdateSignature.ReleaseKey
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
    }

    /// <inheritdoc />
    public Version CurrentVersion { get; }

    /// <inheritdoc />
    public Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken)
    {
        var packageName = UpdateChecker.GetPackageName(FindRuntimeIdentifier(), _location.Kind);

        return new UpdateChecker(_http, _feed, CurrentVersion, packageName).CheckAsync(cancellationToken);
    }

    /// <inheritdoc />
    public string FindProblem(ReleaseInfo release)
    {
        if(_location.Problem != null)
            return _location.Problem;

        if(release.CanInstall)
            return null;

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
    /// The runtime identifier the program was built for, which CF.Cli.csproj writes into its runtimeconfig: the .NET
    /// runtime installed on the machine may name its system differently ("ubuntu.24.04-x64"). A build that was given
    /// none is updated for the system it runs on.
    /// </summary>
    private static string FindRuntimeIdentifier()
    {
        var builtFor = AppContext.GetData(RuntimeIdentifierName) as string;

        if(builtFor != null)
            return builtFor;

        return RuntimeInformation.RuntimeIdentifier;
    }

    private static Version ParseVersion(string text)
    {
        return UpdateChecker.TryParseVersion(text, out var version) ? version : new Version(0, 0, 0, 0);
    }
}