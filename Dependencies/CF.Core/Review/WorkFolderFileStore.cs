using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// The project files as the working folder holds them.
/// </summary>
internal sealed class WorkFolderFileStore : IProjectFileStore
{
    private readonly IFileSystem _fileSystem;

    public WorkFolderFileStore(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public string Key
    {
        get { return string.Empty; }
    }

    public IReadOnlyList<string> FilesIn(string folder)
    {
        try
        {
            return _fileSystem.ListFiles(folder);
        }
        catch(IOException)
        {
            // a folder that cannot be listed holds nothing
        }
        catch(UnauthorizedAccessException)
        {
            // a folder that cannot be listed holds nothing
        }

        return Array.Empty<string>();
    }

    public string ReadText(string path)
    {
        try
        {
            return _fileSystem.ReadAllText(path);
        }
        catch(IOException)
        {
            // a file that cannot be read adds nothing
        }
        catch(UnauthorizedAccessException)
        {
            // a file that cannot be read adds nothing
        }

        return null;
    }
}