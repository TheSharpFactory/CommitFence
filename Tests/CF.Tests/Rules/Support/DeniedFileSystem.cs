using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Rules.Support;

/// <summary>
/// The file system of the machine, except that a file of the given name cannot be read by this user.
/// </summary>
internal sealed class DeniedFileSystem : IFileSystem
{
    private readonly IFileSystem _inner;
    private readonly string _deniedName;

    public DeniedFileSystem(IFileSystem inner, string deniedName)
    {
        _inner = inner;
        _deniedName = deniedName;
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
        if(Path.GetFileName(path) == _deniedName)
            throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");

        return _inner.ReadAllText(path);
    }

    public Stream OpenRead(string path)
    {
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
        _inner.ReplaceFile(source, destination);
    }

    public void CreateFolder(string path)
    {
        _inner.CreateFolder(path);
    }

    public void DeleteFile(string path)
    {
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