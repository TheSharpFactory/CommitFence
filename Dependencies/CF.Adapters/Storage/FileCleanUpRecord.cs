using System;
using System.Globalization;
using System.IO;
using CF.Core.Ports;

namespace CF.Adapters.Storage;

/// <summary>
/// The time of the last look for private copies of gone repositories, as a small file in the data folder. The command
/// line and the app share it: one look a day serves both.
/// </summary>
public sealed class FileCleanUpRecord : ICleanUpRecord
{
    private readonly IDataFolder _dataFolder;

    /// <summary>
    /// Creates the record.
    /// </summary>
    /// <param name="dataFolder">The data folder the record is kept in.</param>
    public FileCleanUpRecord(IDataFolder dataFolder)
    {
        ArgumentNullException.ThrowIfNull(dataFolder);
        _dataFolder = dataFolder;
    }

    private static string FileName { get; } = "clean-up-last-run";

    /// <inheritdoc />
    public DateTime? LastRunUtc
    {
        get { return Read(); }
    }

    /// <inheritdoc />
    public void Save(DateTime ranUtc)
    {
        try
        {
            Directory.CreateDirectory(_dataFolder.RootFolder);
            File.WriteAllText(PathOfFile(), ranUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // the next start looks again
        }
    }

    private DateTime? Read()
    {
        try
        {
            var text = File.ReadAllText(PathOfFile());

            if(DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time))
                return time.ToUniversalTime();

            return null;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return null;
        }
    }

    private string PathOfFile()
    {
        return Path.Combine(_dataFolder.RootFolder, FileName);
    }
}