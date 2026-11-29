using System;
using System.Text;
using CF.Core.Ports;

namespace CF.App.Tests.Support;

/// <summary>
/// A crash log that keeps what it is given in memory and writes nothing anywhere, so that no test touches the data folder of this
/// machine. Whether the real file keeps its cap and holds what it should is tested with the file itself, in CF.Tests.
/// </summary>
internal sealed class RecordingCrashLog : ICrashLog
{
    private readonly StringBuilder _text = new StringBuilder();

    public string Location { get; } = "scratch-folder/crash.log";

    public bool Write(Exception exception)
    {
        _text.AppendLine(exception.ToString());

        return true;
    }

    /// <summary>
    /// Everything written so far, one exception after another; empty when nothing was written.
    /// </summary>
    public string Text()
    {
        return _text.ToString();
    }
}