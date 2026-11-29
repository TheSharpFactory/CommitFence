using System;
using CF.Core.Ports;

namespace CF.App.Shell;

/// <summary>
/// What the program does with an error nobody expected: it writes the error to the crash log and gives back the plain words that
/// tell the person that something failed and where the details are.
/// </summary>
internal sealed class ErrorReport
{
    private readonly ICrashLog _log;

    public ErrorReport(ICrashLog log)
    {
        _log = log;
    }

    /// <summary>
    /// Writes the error to the crash log, when there is one.
    /// </summary>
    /// <param name="exception">The error that nobody expected.</param>
    /// <param name="what">The plain sentence that says what failed.</param>
    /// <returns>The words for the person: what failed, then where the details are, or that they could not be saved.</returns>
    public string Record(Exception exception, string what)
    {
        if(_log == null)
            return what + " The details could not be saved.";

        if(!_log.Write(exception))
            return what + " The details could not be saved.";

        return what + " The details are in " + _log.Location + ".";
    }
}