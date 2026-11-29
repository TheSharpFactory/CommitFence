using System;

namespace CF.Core.Ports;

/// <summary>
/// The record of the errors nobody expected, kept on this machine so that a person can find out what went wrong. An entry
/// holds the time, the version, the operating system and the exception with its message and stack, and nothing else: the
/// log adds no source code, no file contents and no environment variables to what the exception itself says.
/// </summary>
public interface ICrashLog
{
    /// <summary>
    /// The full path of the file the entries are written to.
    /// </summary>
    string Location { get; }

    /// <summary>
    /// Adds one entry for an error nobody expected, and drops the oldest entries when the log holds more than it keeps. It never
    /// throws: a log that fails while the program is failing must not make things worse.
    /// </summary>
    /// <param name="exception">The error that nobody expected.</param>
    /// <returns>True when the entry is in the file; false when the file could not be written.</returns>
    bool Write(Exception exception);
}