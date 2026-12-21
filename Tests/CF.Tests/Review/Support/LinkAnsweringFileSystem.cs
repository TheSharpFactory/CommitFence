using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// The real file system, counting the files it opens, that answers given paths as passing through a link: from the first
/// question, or only from the second one on.
/// </summary>
internal sealed class LinkAnsweringFileSystem : IFileSystem
{
    private readonly CountingFileSystem _inner = new CountingFileSystem();
    private readonly string _workFolder;
    private readonly Dictionary<string, LinkedPath> _answers = new Dictionary<string, LinkedPath>(StringComparer.Ordinal);
    private readonly Dictionary<string, LinkedPath> _laterAnswers = new Dictionary<string, LinkedPath>(StringComparer.Ordinal);
    private int _questions;

    public LinkAnsweringFileSystem(string workFolder)
    {
        _workFolder = workFolder;
    }

    public void Answer(string path, LinkedPath answer)
    {
        _answers[FullPathOf(path)] = answer;
    }

    public void AnswerAfterFirst(string path, LinkedPath answer)
    {
        _laterAnswers[FullPathOf(path)] = answer;
    }

    public int OpensOf(string fileName)
    {
        return _inner.OpensOf(fileName);
    }

    public IReadOnlyList<LinkedPath> FollowLinks(string folder, IReadOnlyList<string> paths)
    {
        var real = _inner.FollowLinks(folder, paths);
        var answers = new List<LinkedPath>(paths.Count);

        _questions++;

        for(var i = 0; i < paths.Count; i++)
        {
            var full = Path.GetFullPath(paths[i]);

            if(_answers.TryGetValue(full, out var given))
            {
                answers.Add(given);
            }
            else if(_questions > 1 && _laterAnswers.TryGetValue(full, out var later))
            {
                answers.Add(later);
            }
            else
            {
                answers.Add(real[i]);
            }
        }

        return answers;
    }

    public bool IsLink(string path)
    {
        return _inner.IsLink(path);
    }

    public bool IsExecutable(string path)
    {
        return _inner.IsExecutable(path);
    }

    public bool IsReadOnly(string path)
    {
        return _inner.IsReadOnly(path);
    }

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

    public IReadOnlyList<string> FindFiles(string folder, string extension, IReadOnlyList<string> skippedFolderNames)
    {
        return _inner.FindFiles(folder, extension, skippedFolderNames);
    }

    public IReadOnlyList<string> ListFiles(string folder)
    {
        return _inner.ListFiles(folder);
    }

    public string ResolveRealPath(string path)
    {
        return _inner.ResolveRealPath(path);
    }

    private string FullPathOf(string path)
    {
        return Path.GetFullPath(Path.Combine(_workFolder, path.Replace('/', Path.DirectorySeparatorChar)));
    }
}