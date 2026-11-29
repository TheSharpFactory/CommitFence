namespace CF.Core.Ports;

/// <summary>
/// The user's own git settings (the global file), behind a port so that a check can point them at a scratch file and
/// Core starts no process.
/// </summary>
public interface IUserGitSettings
{
    /// <summary>
    /// The value of the setting, or nothing when it is not set.
    /// </summary>
    /// <param name="key">The global Git configuration key to read.</param>
    /// <returns>The configured value, or <c>null</c> when the key is unset.</returns>
    string Read(string key);

    /// <summary>
    /// Sets the value, replacing the one that was there. Throws a <see cref="GitException" /> when git cannot write it.
    /// </summary>
    /// <param name="key">The global Git configuration key to write.</param>
    /// <param name="value">The value to assign to <paramref name="key"/>.</param>
    void Write(string key, string value);
}