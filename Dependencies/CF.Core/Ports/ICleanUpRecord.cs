using System;

namespace CF.Core.Ports;

/// <summary>
/// When this machine last looked for private copies of repositories that are gone, so that it looks once a day.
/// </summary>
public interface ICleanUpRecord
{
    /// <summary>
    /// The time of the last look, or null when there was none or the record cannot be read.
    /// </summary>
    DateTime? LastRunUtc { get; }

    /// <summary>
    /// Keeps the time of a look. A record that cannot be written is not an error: the next start looks again.
    /// </summary>
    /// <param name="ranUtc">When the look was made.</param>
    void Save(DateTime ranUtc);
}