using System;
using System.IO;
using CF.Core.Fixes;
using CF.Core.Ports;

namespace CF.Core.Services;

/// <summary>Answers that no finding has a fix yet, and applies a previewed fix to a matching working file.</summary>
public sealed class FixService : IFixService
{
    private readonly IFileSystem _files;

    /// <summary>Creates the service that previews and applies fixes.</summary>
    /// <param name="files">The file system used to read and update source.</param>
    public FixService(IFileSystem files)
    {
        _files = files;
    }

    private static string ChangedFile { get; } = "The file changed after the review. Review again to fix this one.";

    /// <inheritdoc />
    public FixAnswer SuggestFix(FixRequest request)
    {
        return new FixAnswer();
    }

    /// <inheritdoc />
    public FixApplied ApplyFix(Fix fix)
    {
        try
        {
            var folder = fix.Repository.WorkFolder;

            if(!TryFileIn(folder, fix.File, out var path) || !Matches(path, fix.Before))
                return new FixApplied(ChangedFile) { FileChanged = true };

            return Replace(fix, path);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is TimeoutException)
        {
            return new FixApplied(exception.Message);
        }
    }

    private FixApplied Replace(Fix fix, string path)
    {
        var temporaryPath = path + $".{Guid.NewGuid():N}.new";

        _files.WriteNewFile(temporaryPath, fix.After.Span);
        try
        {
            if(!TryFileIn(fix.Repository.WorkFolder, fix.File, out _) || !Matches(path, fix.Before))
                return new FixApplied(ChangedFile) { FileChanged = true };

            _files.ReplaceFile(temporaryPath, path);
            return new FixApplied();
        }
        finally
        {
            _files.DeleteFile(temporaryPath);
        }
    }

    private bool Matches(string path, ReadOnlyMemory<byte> expected)
    {
        return _files.FileExists(path) && ReadBytes(path).AsSpan().SequenceEqual(expected.Span);
    }

    private byte[] ReadBytes(string path)
    {
        using(var input = _files.OpenRead(path))
        {
            using(var bytes = new MemoryStream())
            {
                input.CopyTo(bytes);
                return bytes.ToArray();
            }
        }
    }

    private bool TryFileIn(string folder, string file, out string path)
    {
        var root = _files.ResolveRealPath(folder);

        path = Path.GetFullPath(file, root);
        var relative = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');

        return !Path.IsPathRooted(file) && file.Length > 0
            && string.Equals(relative, file, StringComparison.Ordinal)
            && HasPlainSegments(relative.AsSpan())
            && string.Equals(_files.ResolveRealPath(path), path, StringComparison.Ordinal);
    }

    private static bool HasPlainSegments(ReadOnlySpan<char> remaining)
    {
        while(!remaining.IsEmpty)
        {
            var separator = remaining.IndexOf('/');
            var part = separator < 0 ? remaining : remaining.Slice(0, separator);

            if(part.SequenceEqual(".") || part.SequenceEqual("..") || part.Contains(':'))
                return false;

            remaining = separator < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(separator + 1);
        }

        return true;
    }
}