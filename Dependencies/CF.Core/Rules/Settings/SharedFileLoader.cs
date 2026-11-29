using System;
using System.IO;
using CF.Core.Ports;

namespace CF.Core.Rules.Settings;

/// <summary>
/// Finds and reads the shared rule files a repository file extends, for one repository file.
/// </summary>
/// <remarks>
/// A relative path is taken from the folder of the repository file. A review reads that file from a private copy of the
/// tree, which holds neither a sibling folder of the repository nor the files of a git submodule: when the path leaves
/// the copy, or the file is not in it, the path is taken from the repository's own work folder instead.
/// </remarks>
internal sealed class SharedFileLoader
{
    private readonly IFileSystem _fileSystem;
    private readonly SettingsReader _reader;
    private readonly string _settingsFolder;
    private readonly string _workFolder;

    public SharedFileLoader(IFileSystem fileSystem, SettingsReader reader, string settingsPath, string workFolder)
    {
        _fileSystem = fileSystem;
        _reader = reader;
        _settingsFolder = Path.GetDirectoryName(Path.GetFullPath(settingsPath));
        _workFolder = workFolder;
    }

    /// <summary>
    /// Reads the shared file the repository names. Throws a <see cref="SettingsException" /> that holds the full path
    /// when the file is missing, cannot be read or is wrong.
    /// </summary>
    public SharedRuleFile Load(string path)
    {
        var fullPath = Locate(path);
        string text;

        try
        {
            text = ReadText(fullPath);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            throw new SettingsException($"The shared rule file {fullPath} cannot be read: {exception.Message}");
        }

        try
        {
            return _reader.ReadShared(text, path, fullPath);
        }
        catch(SettingsException exception)
        {
            throw new SettingsException(SettingsFileName.FormatError(fullPath, exception));
        }
    }

    /// <summary>
    /// The requires key of the shared file, read leniently; nothing when the file is missing, cannot be read or says none.
    /// </summary>
    public string TryReadRequires(string path)
    {
        try
        {
            var fullPath = Locate(path);

            return _fileSystem.FileExists(fullPath) ? SettingsReader.ReadRequires(_fileSystem.ReadAllText(fullPath)) : null;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException || exception is SettingsException)
        {
            return null;
        }
    }

    /// <summary>
    /// Makes sure the shared file can be read at all: throws a <see cref="SettingsException" /> that names it when the path
    /// is not a path, the file is missing or it cannot be read. What is in the file is not judged here.
    /// </summary>
    public void CheckAvailable(string path)
    {
        var fullPath = Locate(path);

        try
        {
            ReadText(fullPath);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            throw new SettingsException($"The shared rule file {fullPath} cannot be read: {exception.Message}");
        }
    }

    private string ReadText(string fullPath)
    {
        if(!_fileSystem.FileExists(fullPath))
            throw new SettingsException($"The shared rule file {fullPath} does not exist.");

        return _fileSystem.ReadAllText(fullPath);
    }

    private string Locate(string path)
    {
        if(Path.IsPathRooted(path))
            return FullPathOf(path, null);

        var beside = FullPathOf(path, _settingsFolder);

        if(_workFolder == null || (StaysInside(beside) && _fileSystem.FileExists(beside)))
            return beside;

        return FullPathOf(path, _workFolder);
    }

    /// <summary>
    /// The full path, or a <see cref="SettingsException" /> that names the path as the file writes it when it cannot be a
    /// path at all.
    /// </summary>
    private static string FullPathOf(string path, string folder)
    {
        try
        {
            return folder == null ? Path.GetFullPath(path) : Path.GetFullPath(path, folder);
        }
        catch(Exception exception) when(exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException)
        {
            throw new SettingsException($"The shared rule file {path.Replace("\0", "\\0", StringComparison.Ordinal)} cannot be read: it is not a valid path ({exception.Message}).");
        }
    }

    private bool StaysInside(string fullPath)
    {
        var relative = Path.GetRelativePath(_settingsFolder, fullPath);

        return !Path.IsPathRooted(relative) && string.CompareOrdinal(relative, "..") != 0 && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal);
    }
}