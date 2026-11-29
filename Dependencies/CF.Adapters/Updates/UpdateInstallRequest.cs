using System;
using CF.Core.Updates;

namespace CF.Adapters.Updates;

/// <summary>
/// What one installation of an update needs: the release, where the program is installed, the version it replaces, and
/// how the caller follows and cancels it.
/// </summary>
internal sealed class UpdateInstallRequest
{
    /// <summary>The release to install.</summary>
    public ReleaseInfo Release { get; init; }

    /// <summary>Where the running program is installed.</summary>
    public InstallLocation Location { get; init; }

    /// <summary>The version of the running program, which the release replaces.</summary>
    public Version CurrentVersion { get; init; }

    /// <summary>Told each step of the installation; null when nobody follows it.</summary>
    public IProgress<UpdateProgress> Progress { get; init; }

    /// <summary>Lets the caller cancel the installation until the files are replaced; null when it cannot be cancelled.</summary>
    public UpdateCancellation Cancellation { get; init; }
}