using CF.Adapters.Machine;
using CF.Core.Ports;
using CF.Core.Services;

namespace CF.Composition;

/// <summary>
/// Puts the crash log together without the rest of the services, so that it works when the services could not be put together
/// at all.
/// </summary>
public static class CrashLogs
{
    /// <summary>
    /// Builds the crash log of this machine: in the product's data folder (COMMITFENCE_DATA_FOLDER moves it), dated by the system
    /// clock and marked with the version of the running program.
    /// </summary>
    /// <returns>The crash log, ready to write to.</returns>
    public static ICrashLog Create()
    {
        var version = new ProductInfoService().Version;

        return new FileCrashLog(new UserDataFolder(), new SystemClock(), version);
    }
}