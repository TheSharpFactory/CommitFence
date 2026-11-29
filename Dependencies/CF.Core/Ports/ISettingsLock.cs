using System;

namespace CF.Core.Ports;

/// <summary>
/// The lock that makes two commands that change the same settings file take turns, so that neither loses the other's
/// edit.
/// </summary>
public interface ISettingsLock
{
    /// <summary>
    /// Waits for the lock of this settings file and takes it. Disposing the result gives it back. Throws
    /// <see cref="TimeoutException" /> when it cannot be had within a bounded time.
    /// </summary>
    /// <param name="settingsPath">The path to the settings file being locked.</param>
    /// <returns>A handle whose disposal releases the settings file lock.</returns>
    IDisposable Take(string settingsPath);
}