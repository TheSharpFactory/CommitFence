using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CF.Core.Ports;
using CF.Core.Texts;

namespace CF.Adapters.Machine;

/// <summary>
/// The files of the machine the program runs on.
/// </summary>
public sealed class SystemFileSystem : IFileSystem
{
    private static int MaxLinkDepth { get; } = 16;
    private static UnixFileMode ExecuteBits { get; } = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    private static readonly UTF8Encoding _utf8WithoutMark = new UTF8Encoding(false);

    /// <inheritdoc />
    public bool FileExists(string path)
    {
        return File.Exists(path);
    }

    /// <inheritdoc />
    public bool FolderExists(string path)
    {
        return Directory.Exists(path);
    }

    /// <inheritdoc />
    public bool IsExecutable(string path)
    {
        return FileExists(path) && (OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & ExecuteBits) != 0);
    }

    /// <inheritdoc />
    public string ReadAllText(string path)
    {
        return File.ReadAllText(path);
    }

    /// <inheritdoc />
    public Stream OpenRead(string path)
    {
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    /// <inheritdoc />
    public void WriteAllText(string path, string content)
    {
        File.WriteAllText(path, content, _utf8WithoutMark);
    }

    /// <inheritdoc />
    public void WriteNewFile(string path, string content)
    {
        WriteNewFile(path, _utf8WithoutMark.GetBytes(content));
    }

    /// <inheritdoc />
    public void WriteNewFile(string path, ReadOnlySpan<byte> content)
    {
        using(var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            try
            {
                stream.Write(content);
                stream.Flush(true);
            }
            catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
            {
                stream.Dispose();
                File.Delete(path);
                throw;
            }
        }
    }

    /// <inheritdoc />
    public bool IsReadOnly(string path)
    {
        return new FileInfo(path).IsReadOnly;
    }

    /// <inheritdoc/>
    public bool IsLink(string path)
    {
        try
        {
            return File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
        }
        catch(IOException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public void WriteHook(string path, byte[] original, byte[] content)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";

        WriteNewFile(temporary, content);
        try
        {
            if(original != null)
            {
                if(IsLink(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(original))
                    throw new IOException("the hook changed after it was read");

                if(File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
                    throw new UnauthorizedAccessException("the file is read-only");
            }

            if(!OperatingSystem.IsWindows())
            {
                var mode = original == null
                    ? File.GetUnixFileMode(temporary) | ExecuteBits
                    : File.GetUnixFileMode(path) | UnixFileMode.UserExecute;

                File.SetUnixFileMode(temporary, mode);
            }

            File.Move(temporary, path, original != null);
        }
        finally
        {
            DeleteFile(temporary);
        }
    }

    /// <inheritdoc />
    public void ReplaceFile(string source, string destination)
    {
        File.Move(source, destination, true);
    }

    /// <inheritdoc />
    public void CreateFolder(string path)
    {
        Directory.CreateDirectory(path);
    }

    /// <inheritdoc />
    public void DeleteFile(string path)
    {
        if(File.Exists(path))
            File.Delete(path);
    }

    /// <inheritdoc />
    public void DeleteFolder(string path)
    {
        if(Directory.Exists(path))
            Directory.Delete(path, true);
    }

    /// <inheritdoc />
    public long FileSize(string path)
    {
        return new FileInfo(path).Length;
    }

    /// <inheritdoc />
    public DateTime LastWriteTimeUtc(string path)
    {
        return File.GetLastWriteTimeUtc(path);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> FindFiles(string folder, string extension, IReadOnlyList<string> skippedFolderNames)
    {
        var found = new List<string>();

        Collect(folder, extension, skippedFolderNames, found);
        found.Sort(StringComparer.Ordinal);

        return found;
    }

    private static void Collect(string folder, string extension, IReadOnlyList<string> skippedFolderNames, List<string> found)
    {
        var directory = new DirectoryInfo(folder);

        // a file system may spell an ending or a folder name in any letter case, so the case is ignored here
        foreach(var file in directory.EnumerateFiles())
        {
            if(file.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase) && !IsLinked(file))
                found.Add(file.FullName);
        }

        foreach(var child in directory.EnumerateDirectories())
        {
            if(!skippedFolderNames.Contains(child.Name, StringComparer.OrdinalIgnoreCase) && !IsLinked(child))
                Collect(child.FullName, extension, skippedFolderNames, found);
        }
    }

    // A symbolic link or a junction leads wherever its target is, also outside the folder searched. The reparse point attribute
    // alone does not tell: folders kept by OneDrive and similar programs carry it and are ordinary folders, so it only avoids
    // asking for the link target of an entry that cannot be a link. An entry whose test fails is treated as a link: what
    // cannot be told is not followed.
    private static bool IsLinked(FileSystemInfo entry)
    {
        try
        {
            if(!entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return false;

            return entry.LinkTarget != null;
        }
        catch(IOException)
        {
            return true;
        }
        catch(UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ListFiles(string folder)
    {
        var files = new List<string>(Directory.GetFiles(folder));

        files.Sort(StringComparer.Ordinal);

        return files;
    }

    /// <inheritdoc />
    public IReadOnlyList<LinkedPath> FollowLinks(string folder, IReadOnlyList<string> paths)
    {
        var follower = new LinkFollower(folder, MaxLinkDepth);
        var answers = new List<LinkedPath>(paths.Count);

        foreach(var path in paths)
        {
            answers.Add(follower.Follow(path));
        }

        return answers;
    }

    /// <inheritdoc />
    public string ResolveRealPath(string path)
    {
        return ResolveRealPath(Path.GetFullPath(path), 0);
    }

    private static string ResolveRealPath(string fullPath, int depth)
    {
        // a link that points back at itself ends here, with the path as it is
        if(OperatingSystem.IsWindows() || depth > MaxLinkDepth)
            return fullPath;

        var current = Path.GetPathRoot(fullPath);

        if(current == null)
            current = string.Empty;

        var parts = TextPieces.NonEmptyPiecesOf(fullPath.AsSpan(current.Length), Path.DirectorySeparatorChar);

        for(var i = 0; i < parts.Count; i++)
        {
            var next = Path.Combine(current, parts[i]);
            var target = FindLinkTarget(next);

            if(target == null)
            {
                current = next;
                continue;
            }

            var rest = string.Join(Path.DirectorySeparatorChar, parts.GetRange(i + 1, parts.Count - i - 1));

            return ResolveRealPath(Path.GetFullPath(Path.Combine(target, rest)), depth + 1);
        }

        return current;
    }

    private static string FindLinkTarget(string path)
    {
        try
        {
            FileSystemInfo entry = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);

            if(entry.LinkTarget == null)
                return null;

            var target = entry.ResolveLinkTarget(true);

            if(target == null)
                return null;

            return target.FullName;
        }
        catch(IOException)
        {
            return null;
        }
    }
}