using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using CF.Core.Ports;

namespace CF.Adapters.Machine;

/// <summary>
/// The crash log as one text file in the data folder. Each entry starts with a marker line and holds the time, the version, the
/// operating system and the exception with its stack. The file keeps the newest entries only and cuts an error's text at a
/// fixed length, so it cannot grow without end.
/// </summary>
public sealed class FileCrashLog : ICrashLog
{
    private static readonly Lock _writing = new Lock();
    private readonly IDataFolder _dataFolder;
    private readonly IClock _clock;
    private readonly string _version;

    /// <summary>
    /// Creates the log.
    /// </summary>
    /// <param name="dataFolder">The data folder the log file is in.</param>
    /// <param name="clock">The clock that dates each entry.</param>
    /// <param name="version">The version of the program, written in each entry.</param>
    public FileCrashLog(IDataFolder dataFolder, IClock clock, string version)
    {
        _dataFolder = dataFolder;
        _clock = clock;
        _version = version;
    }

    /// <summary>
    /// How many entries the file keeps: the newest fifty. An entry is a few kilobytes at most, so the file stays far below a
    /// megabyte, and fifty are enough to show what went wrong and how often.
    /// </summary>
    public static int EntriesKept { get; } = 50;

    private static string FileName { get; } = "crash.log";

    /// <summary>
    /// How many characters of an error's text an entry keeps. A stack is a few thousand; an error that carries a whole build's
    /// output in its message is cut here, so that fifty entries stay a small file.
    /// </summary>
    public static int ErrorCharactersKept { get; } = 32000;

    private static string EntryMarker { get; } = "=== CommitFence crash ";

    /// <inheritdoc />
    public string Location
    {
        get { return Path.Combine(_dataFolder.RootFolder, FileName); }
    }

    /// <inheritdoc />
    public bool Write(Exception exception)
    {
        try
        {
            lock(_writing)
            {
                Directory.CreateDirectory(_dataFolder.RootFolder);
                var kept = KeepNewest(ReadEntries(), EntriesKept - 1);

                File.WriteAllText(Location, kept + FormatEntry(exception), Encoding.UTF8);
            }

            return true;
        }
        catch(Exception)
        {
            return false;
        }
    }

    private string ReadEntries()
    {
        if(!File.Exists(Location))
            return string.Empty;

        return File.ReadAllText(Location, Encoding.UTF8);
    }

    private string FormatEntry(Exception exception)
    {
        var entry = new StringBuilder();

        entry.Append(EntryMarker).Append(_clock.Now.ToString("o", CultureInfo.InvariantCulture)).AppendLine(" ===");
        entry.Append("Version: ").AppendLine(_version);
        entry.Append("System: ").AppendLine(RuntimeInformation.OSDescription);
        entry.AppendLine(CutToKept(exception.ToString()));
        entry.AppendLine();

        return entry.ToString();
    }

    private static string CutToKept(string error)
    {
        if(error.Length <= ErrorCharactersKept)
            return error;

        var cut = (error.Length - ErrorCharactersKept).ToString(CultureInfo.InvariantCulture);

        return error.AsSpan(0, ErrorCharactersKept).ToString() + Environment.NewLine + "(" + cut + " more characters were cut)";
    }

    private static string KeepNewest(string text, int count)
    {
        var starts = FindEntryStarts(text);

        if(starts.Count <= count)
            return text;

        var first = starts[starts.Count - count];

        return text.AsSpan(first).ToString();
    }

    private static List<int> FindEntryStarts(string text)
    {
        var starts = new List<int>();
        var offset = 0;

        while(offset < text.Length)
        {
            var found = text.AsSpan(offset).IndexOf(EntryMarker.AsSpan(), StringComparison.Ordinal);

            if(found < 0)
                break;

            var at = offset + found;

            if(at == 0 || text[at - 1] == '\n')
                starts.Add(at);

            offset = at + EntryMarker.Length;
        }

        return starts;
    }
}