using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using CF.Core.Ports;
using CF.Core.Updates;

namespace CF.Tests;

/// <summary>
/// An updater that answers from what the test sets and records what it was asked; it touches no file and no network.
/// </summary>
internal sealed class FakeUpdater : IUpdater
{
    public Version CurrentVersion { get; set; } = new Version(1, 0, 0, 0);

    public UpdateCheckResult Result { get; set; } = new UpdateCheckResult { Status = UpdateCheckStatus.UpToDate, Release = new ReleaseInfo { Version = new Version(1, 0, 0, 0) } };

    public string Problem { get; set; }

    public Exception InstallFailure { get; set; }

    public int Checks { get; private set; }

    public int Installs { get; private set; }

    public int CleanUps { get; private set; }

    public string StartArgument { get; private set; }

    /// <summary>
    /// When set, an install waits for it (or for the cancellation) before it ends.
    /// </summary>
    public TaskCompletionSource HoldInstall { get; set; }

    public Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken)
    {
        Checks++;
        return Task.FromResult(Result);
    }

    public string FindProblem(ReleaseInfo release)
    {
        return Problem;
    }

    public async Task InstallAsync(ReleaseInfo release, IProgress<UpdateProgress> progress, UpdateCancellation cancellation)
    {
        Installs++;
        if(progress != null)
            progress.Report(new UpdateProgress { Stage = UpdateStage.Downloading, Percent = 40 });

        if(HoldInstall != null)
        {
            var token = cancellation == null ? CancellationToken.None : cancellation.Token;

            await HoldInstall.Task.WaitAsync(token);
        }

        if(InstallFailure != null)
            throw InstallFailure;

        if(cancellation != null && !cancellation.TryBeginReplacing())
            throw new OperationCanceledException(cancellation.Token);

        if(progress != null)
            progress.Report(new UpdateProgress { Stage = UpdateStage.Replacing });
    }

    public Task CleanUpAsync(int attempts)
    {
        CleanUps++;
        return Task.CompletedTask;
    }

    public ProcessStartInfo CreateStartInfo(string argument)
    {
        StartArgument = argument;
        var startInfo = new ProcessStartInfo("commitfenceapp");

        if(argument != null)
            startInfo.ArgumentList.Add(argument);

        return startInfo;
    }

    public static UpdateCheckResult Available(string version, string notes = null, bool withPage = true)
    {
        var release = new ReleaseInfo
        {
            Version = Version.Parse(version),
            Notes = notes,
            PageUri = withPage ? new Uri("https://github.com/TheSharpFactory/CommitFence/releases/tag/v" + version) : null,
            PackageName = "CommitFence-win-x64.zip",
            PackageUri = new Uri("https://example.com/a.zip"),
            ChecksumsUri = new Uri("https://example.com/SHA256SUMS.txt"),
            SignatureUri = new Uri("https://example.com/SHA256SUMS.txt.sig")
        };

        return new UpdateCheckResult { Status = UpdateCheckStatus.Available, Release = release };
    }
}