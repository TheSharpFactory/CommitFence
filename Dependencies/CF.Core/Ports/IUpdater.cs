using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using CF.Core.Updates;

namespace CF.Core.Ports;

/// <summary>
/// Updating the program in place: asking for the latest release, downloading and checking it, and replacing the
/// program's files with it.
/// </summary>
public interface IUpdater
{
    /// <summary>
    /// The version of the running program.
    /// </summary>
    Version CurrentVersion { get; }

    /// <summary>
    /// Asks for the latest release and compares its version with this one. A failure is a result, never an exception.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the remote check.</param>
    /// <returns>The update check outcome, including release details when an update is available.</returns>
    Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The reason the program cannot install this release here, for the user (a copy that is not a release download,
    /// a release without a download for this system); null when it can.
    /// </summary>
    /// <param name="release">The release metadata to evaluate against the current installation.</param>
    /// <returns>An explanation for why installation is unavailable, or <c>null</c> if it can proceed.</returns>
    string FindProblem(ReleaseInfo release);

    /// <summary>
    /// Downloads the release, checks it, and replaces the program's files with it. <paramref name="progress" /> and
    /// <paramref name="cancellation" /> may be null. Throws <see cref="UpdateException" /> with a message for the user
    /// when a step fails, in which case the program is as it was.
    /// </summary>
    /// <param name="release">The release to download and install.</param>
    /// <param name="progress">Optional progress receiver for download and extraction stages.</param>
    /// <param name="cancellation">Optional cancellation control for aborting the update.</param>
    /// <returns>A task that completes once the updated files are in place.</returns>
    /// <exception cref="OperationCanceledException">The update was cancelled.</exception>
    Task InstallAsync(ReleaseInfo release, IProgress<UpdateProgress> progress, UpdateCancellation cancellation);

    /// <summary>
    /// Deletes what an earlier update left in the program's folder. A file of the old program that is still running
    /// cannot be deleted on Windows, so this tries <paramref name="attempts" /> times, a second apart.
    /// </summary>
    /// <param name="attempts">Maximum number of cleanup tries spaced one second apart.</param>
    /// <returns>A task that completes when leftover files are removed or attempts are exhausted.</returns>
    Task CleanUpAsync(int attempts);

    /// <summary>
    /// How to start this program again from where it is, with the argument if there is one (the folder it works on).
    /// </summary>
    /// <param name="argument">An optional command-line argument to pass to the restarted program, or <c>null</c>.</param>
    /// <returns>The process start configuration for relaunching the program.</returns>
    ProcessStartInfo CreateStartInfo(string argument);
}