using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// The real file system, with a hook that is told before each text is read and may hold the reader until the test lets it
/// go.
/// </summary>
internal sealed class ObservedFileSystem : IFileSystem
{
    private readonly SystemFileSystem _inner = new SystemFileSystem();
    private readonly Action<string> _beforeRead;
    private readonly Action<string, string> _afterRead;

    public ObservedFileSystem(Action<string> beforeRead, Action<string, string> afterRead)
    {
        _beforeRead = beforeRead;
        _afterRead = afterRead;
    }

    /// <summary>Every folder the review asked to list, in the order it asked.</summary>
    public List<string> ListedFolders { get; } = new List<string>();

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
        _beforeRead(path);
        var text = _inner.ReadAllText(path);

        _afterRead(path, text);

        return text;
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
        ListedFolders.Add(folder);

        return _inner.ListFiles(folder);
    }

    public IReadOnlyList<string> FindFiles(string folder, string extension, IReadOnlyList<string> skippedFolderNames)
    {
        return _inner.FindFiles(folder, extension, skippedFolderNames);
    }
}