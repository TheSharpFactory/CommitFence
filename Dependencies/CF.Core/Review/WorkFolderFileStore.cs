using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;
using CF.Core.Rules;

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

    /// <remarks>Nothing is opened before every part of the path below the repository's folder is known to be no link.</remarks>
    public string ReadConfig(string repositoryFolder, string absolutePath)
    {
        var name = Path.GetRelativePath(repositoryFolder, absolutePath).Replace('\\', '/');
        var answer = _fileSystem.FollowLinks(repositoryFolder, new string[] { absolutePath })[0];

        if(answer.ReadError != null)
            throw Unreadable(name);

        if(answer.Kind != LinkKind.None)
            throw new AnalysisNotReadyException(name + " is not read: it is a link or lies behind one.");

        try
        {
            return _fileSystem.ReadAllText(absolutePath);
        }
        catch(FileNotFoundException)
        {
            return null;
        }
        catch(DirectoryNotFoundException)
        {
            return null;
        }
        catch(IOException)
        {
            throw Unreadable(name);
        }
        catch(UnauthorizedAccessException)
        {
            throw Unreadable(name);
        }
    }

    // what the system says of the failure is left out: it names the path on this machine
    private static AnalysisNotReadyException Unreadable(string name)
    {
        return new AnalysisNotReadyException(name + " cannot be read. Check that you have access to it and to its folders.");
    }
}