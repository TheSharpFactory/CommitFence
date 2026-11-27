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
    private readonly string? _workFolder;

    public SharedFileLoader(IFileSystem fileSystem, SettingsReader reader, string settingsPath, string? workFolder)
    {
        _fileSystem = fileSystem;
        _reader = reader;
        _settingsFolder = Path.GetDirectoryName(Path.GetFullPath(settingsPath))!;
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
        catch(Exception exception) when(exception is IOException or UnauthorizedAccessException)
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
    public string? TryReadRequires(string path)
    {
        var fullPath = Locate(path);
        try
        {
            return _fileSystem.FileExists(fullPath) ? SettingsReader.ReadRequires(_fileSystem.ReadAllText(fullPath)) : null;
        }
        catch(Exception exception) when(exception is IOException or UnauthorizedAccessException)
        {
            return null;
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
            return Path.GetFullPath(path);

        var beside = Path.GetFullPath(path, _settingsFolder);
        if(_workFolder == null || (StaysInside(beside) && _fileSystem.FileExists(beside)))
            return beside;

        return Path.GetFullPath(path, _workFolder);
    }

    private bool StaysInside(string fullPath)
    {
        var relative = Path.GetRelativePath(_settingsFolder, fullPath);
        return !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal);
    }
}
