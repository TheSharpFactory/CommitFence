using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using CF.Core.Ports;
using CF.Core.Updates;

namespace CF.App.Tests.Support;

/// <summary>
/// An updater that answers from what the test sets and records what it was asked; it touches no file and no network.
/// </summary>
internal sealed class FakeUpdater : IUpdater
{
    private readonly List<UpdateProgress> _held = new List<UpdateProgress>();

    public Version CurrentVersion { get; } = Version.Parse(Samples.InstalledVersion);

    public UpdateCheckResult Result { get; set; } = UpToDate();

    public string Problem { get; set; }

    public Exception InstallFailure { get; set; }

    public int Checks { get; private set; }

    /// <summary>
    /// The progress the last install was given: a test reports through it after the install has ended, as a late report would.
    /// </summary>
    public IProgress<UpdateProgress> LastProgress { get; private set; }

    /// <summary>
    /// When the reports of an install are delivered.
    /// </summary>
    public ProgressDelivery Delivery { get; set; }

    /// <summary>
    /// Delivers the reports that were held back (the ones of an install with <see cref="ProgressDelivery.After"/>).
    /// </summary>
    public void DeliverHeld()
    {
        foreach(var report in _held)
        {
            ReportToLastProgress(report);
        }

        _held.Clear();
    }

    private void ReportToLastProgress(UpdateProgress report)
    {
        if(LastProgress != null)
            LastProgress.Report(report);
    }

    private void Report(UpdateProgress report)
    {
        if(Delivery == ProgressDelivery.Before)
        {
            ReportToLastProgress(report);
        }
        else if(Delivery == ProgressDelivery.After)
        {
            _held.Add(report);
        }
    }

    public int Installs { get; private set; }

    public string StartArgument { get; private set; }

    /// <summary>
    /// When set, an install waits for it (or for the cancellation) before it ends.
    /// </summary>
    public TaskCompletionSource HoldInstall { get; set; }

    /// <summary>
    /// Set when an install has begun and reported its first progress.
    /// </summary>
    public TaskCompletionSource InstallStarted { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// When set, a check waits for it before it answers.
    /// </summary>
    public TaskCompletionSource HoldCheck { get; set; }

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken)
    {
        Checks++;

        if(HoldCheck != null)
            await HoldCheck.Task;

        return Result;
    }

    public string FindProblem(ReleaseInfo release)
    {
        return Problem;
    }

    public async Task InstallAsync(ReleaseInfo release, IProgress<UpdateProgress> progress, UpdateCancellation cancellation)
    {
        Installs++;
        LastProgress = progress;
        Report(new UpdateProgress { Stage = UpdateStage.Downloading, Percent = 40 });
        InstallStarted.TrySetResult();

        if(HoldInstall != null)
            await HoldInstall.Task.WaitAsync(TokenOf(cancellation));

        if(InstallFailure != null)
            throw InstallFailure;

        if(cancellation != null && !cancellation.TryBeginReplacing())
            throw new OperationCanceledException(cancellation.Token);

        Report(new UpdateProgress { Stage = UpdateStage.Replacing });
    }

    public Task CleanUpAsync(int attempts)
    {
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

    public static UpdateCheckResult UpToDate()
    {
        return new UpdateCheckResult { Status = UpdateCheckStatus.UpToDate, Release = new ReleaseInfo { Version = Version.Parse(Samples.InstalledVersion) } };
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

    private static CancellationToken TokenOf(UpdateCancellation cancellation)
    {
        if(cancellation == null)
            return CancellationToken.None;

        return cancellation.Token;
    }
}