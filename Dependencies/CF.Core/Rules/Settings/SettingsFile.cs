using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CF.Core.Ports;
using CF.Core.Setup;

namespace CF.Core.Rules.Settings;

/// <summary>
/// The settings file as a file: reads its text through the file system port and hands it to the reader, so that every
/// way into the file says the same thing when it is missing or cannot be read.
/// </summary>
public sealed class SettingsFile
{
    private static readonly Encoding[] _markedEncodings =
        new Encoding[] { Encoding.UTF32, new UTF32Encoding(true, true), Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode };

    private readonly IFileSystem _fileSystem;
    private readonly SettingsReader _reader;

    /// <summary>
    /// Creates the helper over a file system and a reader.
    /// </summary>
    /// <param name="fileSystem">The file system that supplies the settings.</param>
    /// <param name="reader">The reader that validates the settings text.</param>
    public SettingsFile(IFileSystem fileSystem, SettingsReader reader)
    {
        _fileSystem = fileSystem;
        _reader = reader;
    }

    /// <summary>
    /// The settings in the file, which must exist. Throws a <see cref="SettingsException" /> when the file is missing,
    /// cannot be read or is wrong.
    /// </summary>
    /// <param name="settingsPath">The repository settings file to read.</param>
    /// <returns>The effective settings after merging any shared files.</returns>
    public RuleSettings Read(string settingsPath)
    {
        return Read(settingsPath, null);
    }

    /// <summary>
    /// The settings in the file, which must exist, with the shared rule files it extends read and merged in. A relative
    /// path in <c>extends</c> is taken from the folder of the file; when it leaves that folder, or the file is not
    /// there, from the work folder instead (a review reads the file from a private copy of the tree).
    /// </summary>
    /// <param name="settingsPath">The repository settings file to read.</param>
    /// <param name="workFolder">The work folder used as a fallback for shared paths.</param>
    /// <returns>The effective settings after merging any shared files.</returns>
    public RuleSettings Read(string settingsPath, string workFolder)
    {
        return ParseAt(settingsPath, ReadText(settingsPath), workFolder);
    }

    /// <summary>
    /// The settings the text holds, as the file at that path would give them: the shared files it extends are read.
    /// </summary>
    /// <param name="settingsPath">The path used to resolve shared files.</param>
    /// <param name="text">The settings JSON to parse.</param>
    /// <param name="workFolder">The work folder used as a fallback for shared paths.</param>
    /// <returns>The effective settings after merging any shared files.</returns>
    public RuleSettings ParseAt(string settingsPath, string text, string workFolder = null)
    {
        return _reader.Read(text, new SharedFileLoader(_fileSystem, _reader, settingsPath, workFolder));
    }

    /// <summary>Reads settings when a file exists, applying the same validation as a required read.</summary>
    /// <param name="settingsPath">The repository settings file to read when it exists.</param>
    /// <returns>The effective settings, or null when the file is absent.</returns>
    public RuleSettings ReadIfPresent(string settingsPath)
    {
        return _fileSystem.FileExists(settingsPath) ? Read(settingsPath) : null;
    }

    /// <summary>
    /// The text of the file, which must exist. Throws a <see cref="SettingsException" /> when the file is missing or
    /// cannot be read.
    /// </summary>
    /// <param name="settingsPath">The repository settings file to read.</param>
    /// <returns>The file contents as text.</returns>
    public string ReadText(string settingsPath)
    {
        return ReadFrom(settingsPath, _fileSystem.ReadAllText);
    }

    internal SettingsVersion ReadVersion(string settingsPath)
    {
        return ReadFrom(settingsPath, ReadVersionAt);
    }

    private SettingsVersion ReadVersionAt(string path)
    {
        using(var file = _fileSystem.OpenRead(path))
        {
            using(var snapshot = new MemoryStream())
            {
                file.CopyTo(snapshot);
                snapshot.Position = 0;

                var revision = RevisionOf(snapshot);
                var text = Decode(snapshot.GetBuffer().AsSpan(0, (int)snapshot.Length));

                return new SettingsVersion(text, revision);
            }
        }
    }

    private static string Decode(ReadOnlySpan<byte> bytes)
    {
        foreach(var encoding in _markedEncodings)
        {
            if(bytes.StartsWith(encoding.Preamble))
                return encoding.GetString(bytes.Slice(encoding.Preamble.Length));
        }

        return Encoding.UTF8.GetString(bytes);
    }

    internal static string RevisionOf(Stream bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private T ReadFrom<T>(string settingsPath, Func<string, T> read)
    {
        if(!_fileSystem.FileExists(settingsPath))
            throw new SettingsException("The settings file does not exist.");

        try
        {
            return read(settingsPath);
        }
        catch(IOException exception)
        {
            throw new SettingsException("The settings file cannot be read: " + exception.Message);
        }
        catch(UnauthorizedAccessException exception)
        {
            throw new SettingsException("The settings file cannot be read: " + exception.Message);
        }
    }

    /// <summary>
    /// The requires key of the file, read leniently. Nothing when the file is missing or cannot be read, or has no such
    /// key.
    /// </summary>
    /// <param name="settingsPath">The repository settings file to inspect.</param>
    /// <returns>The version as written, or null when unavailable.</returns>
    public string ReadRequires(string settingsPath)
    {
        if(!_fileSystem.FileExists(settingsPath))
            return null;

        try
        {
            return SettingsReader.ReadRequires(_fileSystem.ReadAllText(settingsPath));
        }
        catch(IOException)
        {
            return null;
        }
        catch(UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The highest requires of the file and of the shared files it extends, read leniently like
    /// <see cref="ReadRequires" />: nothing when no file states one. A shared file that is missing or cannot be read says
    /// nothing here; the strict read of the settings names it.
    /// </summary>
    /// <param name="settingsPath">The repository settings file to inspect.</param>
    /// <param name="workFolder">The work folder used as a fallback for shared paths.</param>
    /// <returns>The highest readable required version, or null when none was found.</returns>
    public string ReadHighestRequires(string settingsPath, string workFolder = null)
    {
        if(!_fileSystem.FileExists(settingsPath))
            return null;

        string text;

        try
        {
            text = _fileSystem.ReadAllText(settingsPath);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return null;
        }

        var highest = SettingsReader.ReadRequires(text);
        var loader = new SharedFileLoader(_fileSystem, _reader, settingsPath, workFolder);

        foreach(var path in SettingsReader.ReadExtends(text))
        {
            highest = Higher(highest, loader.TryReadRequires(path));
        }

        return highest;
    }

    /// <summary>
    /// Makes sure every shared file the settings file extends can be read, so that a missing or unreadable one is named
    /// before anything else is said about the settings, such as a version refusal that comes from another shared file.
    /// Throws a <see cref="SettingsException" /> that holds the path. Nothing is judged when the settings file itself is
    /// missing, cannot be read or does not hold a usable <c>extends</c> list: the strict read says what is wrong with it.
    /// </summary>
    /// <param name="settingsPath">The repository settings file that names the shared files.</param>
    /// <param name="workFolder">The work folder used as a fallback for shared paths.</param>
    public void CheckSharedFilesAvailable(string settingsPath, string workFolder = null)
    {
        if(!_fileSystem.FileExists(settingsPath))
            return;

        string text;

        try
        {
            text = _fileSystem.ReadAllText(settingsPath);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return;
        }

        var loader = new SharedFileLoader(_fileSystem, _reader, settingsPath, workFolder);

        foreach(var path in SettingsReader.ReadExtends(text))
        {
            loader.CheckAvailable(path);
        }
    }

    private static string Higher(string first, string second)
    {
        if(first == null || second == null)
            return first == null ? second : first;

        return ProductVersion.TryParse(second).CompareTo(ProductVersion.TryParse(first)) > 0 ? second : first;
    }

    /// <summary>
    /// The settings the text holds, as the reader reads them, without the shared files it extends.
    /// </summary>
    /// <param name="text">The settings JSON to parse.</param>
    /// <returns>The settings with the file's own rules in effect.</returns>
    public RuleSettings Parse(string text)
    {
        return _reader.Read(text);
    }

    internal string HigherFeatureVersion(RuleSettings settings)
    {
        return _reader.HigherFeatureVersion(settings);
    }
}