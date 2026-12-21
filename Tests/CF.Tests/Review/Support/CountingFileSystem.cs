using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// The real file system on a temporary folder, as a stand-in that counts how many times each file is opened for reading and
/// can be told to fail a replace, a deletion or both.
/// </summary>
internal sealed class CountingFileSystem : IFileSystem
{
    private readonly SystemFileSystem _inner = new SystemFileSystem();
    private readonly Dictionary<string, int> _opens = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>Whether replacing a file fails.</summary>
    public bool FailsReplace { get; set; }

    /// <summary>Whether deleting a file fails.</summary>
    public bool FailsDelete { get; set; }

    /// <summary>How many times the file of this name was opened for reading, in any folder.</summary>
    public int OpensOf(string fileName)
    {
        var count = 0;

        foreach(var opened in _opens)
        {
            if(string.CompareOrdinal(Path.GetFileName(opened.Key), fileName) == 0)
                count += opened.Value;
        }

        return count;
    }

    public string ResolveRealPath(string path)
    {
        return _inner.ResolveRealPath(path);
    }

    public IReadOnlyList<LinkedPath> FollowLinks(string folder, IReadOnlyList<string> paths)
    {
        return _inner.FollowLinks(folder, paths);
    }

    public bool FileExists(string path)
    {
        return _inner.FileExists(path);
    }

    public bool FolderExists(string path)
    {
        return _inner.FolderExists(path);
    }

    public bool IsExecutable(string path)
    {
        return _inner.IsExecutable(path);
    }

    public bool IsReadOnly(string path)
    {
        return _inner.IsReadOnly(path);
    }

    public bool IsLink(string path)
    {
        return _inner.IsLink(path);
    }

    public string ReadAllText(string path)
    {
        _opens[path] = _opens.GetValueOrDefault(path) + 1;

        return _inner.ReadAllText(path);
    }

    public Stream OpenRead(string path)
    {
        _opens[path] = _opens.GetValueOrDefault(path) + 1;

        return _inner.OpenRead(path);
    }

    public void WriteAllText(string path, string content)
    {
        _inner.WriteAllText(path, content);
    }

    public void WriteNewFile(string path, string content)
    {
        _inner.WriteNewFile(path, content);
    }

    public void WriteNewFile(string path, ReadOnlySpan<byte> content)
    {
        _inner.WriteNewFile(path, content);
    }

    public void WriteHook(string path, byte[] original, byte[] content)
    {
        _inner.WriteHook(path, original, content);
    }

    public void ReplaceFile(string source, string destination)
    {
        if(FailsReplace)
            throw new IOException("the file is in use");

        _inner.ReplaceFile(source, destination);
    }

    public void CreateFolder(string path)
    {
        _inner.CreateFolder(path);
    }

    public void DeleteFile(string path)
    {
        if(FailsDelete)
            throw new IOException("access denied");

        _inner.DeleteFile(path);
    }

    public void DeleteFolder(string path)
    {
        _inner.DeleteFolder(path);
    }

    public long FileSize(string path)
    {
        return _inner.FileSize(path);
    }

    public DateTime LastWriteTimeUtc(string path)
    {
        return _inner.LastWriteTimeUtc(path);
    }

    public IReadOnlyList<string> ListFiles(string folder)
    {
        return _inner.ListFiles(folder);
    }

    public IReadOnlyList<string> FindFiles(string folder, string extension, IReadOnlyList<string> skippedFolderNames)
    {
        return _inner.FindFiles(folder, extension, skippedFolderNames);
    }
}