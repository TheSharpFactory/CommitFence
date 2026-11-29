using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CF.Adapters.Machine;
using CF.Core.Ports;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// The real file system, except that the analyzer of ours is another build of it.
/// </summary>
internal sealed class AnalyzerSwappedFileSystem : IFileSystem
{
    private readonly SystemFileSystem _inner = new SystemFileSystem();

    public bool FileExists(string path)
    {
        return _inner.FileExists(path);
    }

    public bool FolderExists(string path)
    {
        return _inner.FolderExists(path);
    }

    public string ReadAllText(string path)
    {
        return _inner.ReadAllText(path);
    }

    public Stream OpenRead(string path)
    {
        return path.EndsWith("analyzers/CF.Meaning.dll", StringComparison.Ordinal) || path.EndsWith("analyzers\\CF.Meaning.dll", StringComparison.Ordinal) ? new MemoryStream(Encoding.UTF8.GetBytes("another build of the analyzer")) : _inner.OpenRead(path);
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

    public IReadOnlyList<string> FindFiles(string folder, string extension, IReadOnlyList<string> skippedFolderNames)
    {
        return _inner.FindFiles(folder, extension, skippedFolderNames);
    }

    public string ResolveRealPath(string path)
    {
        return _inner.ResolveRealPath(path);
    }
}