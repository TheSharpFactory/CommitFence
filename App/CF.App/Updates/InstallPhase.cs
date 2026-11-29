namespace CF.App.Updates;

/// <summary>
/// Where an update that was started has got to.
/// </summary>
internal enum InstallPhase
{
    None,
    Downloading,
    Cancelling,
    Replacing,
    Installed,
    CouldNotRestart,
    Cancelled,
    Failed
}