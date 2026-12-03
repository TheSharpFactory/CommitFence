using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;
using CF.Core.Texts;

namespace CF.Adapters.Machine;

/// <summary>
/// Follows the symbolic links and junctions of paths below one folder, for one question: only the entries between the
/// folder and each file, and the file itself, are looked at, never the folder or anything above it. A link is followed one
/// step at a time, and only while its target lies inside the folder; of a target outside, nothing is read.
/// </summary>
internal sealed class LinkFollower
{
    private readonly string _root;
    private readonly int _linkLimit;
    private readonly StringComparison _comparison;

    // the answers for the entries already looked at, for this question only
    private readonly Dictionary<string, FollowedPath> _entries;

    /// <summary>
    /// Creates a follower for the paths below the folder.
    /// </summary>
    /// <param name="folder">The folder the paths lie below.</param>
    /// <param name="linkLimit">How many links, one leading to the next, are followed before the end counts as unknown.</param>
    public LinkFollower(string folder, int linkLimit)
    {
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        _linkLimit = linkLimit;
        _comparison = PathComparison();
        _entries = new Dictionary<string, FollowedPath>(StringComparer.FromComparison(_comparison));
    }

    /// <summary>
    /// Where the path ends once its links are followed.
    /// </summary>
    /// <param name="path">A path relative to the folder, or a full path; a path that does not lie below the folder is
    /// answered as passing through no link, and nothing of it is looked at.</param>
    /// <returns>The answer for the path.</returns>
    public LinkedPath Follow(string path)
    {
        var fullPath = Path.GetFullPath(path, _root);

        if(!IsAtOrUnder(fullPath))
            return LinkedPath.Plain(path);

        var end = Walk(Path.GetRelativePath(_root, fullPath), 0);

        if(end.ReadError != null)
            return LinkedPath.Unreadable(path, end.ReadError);

        if(end.Kind == LinkKind.None)
            return LinkedPath.Plain(path);

        var link = RelativeName(end.Link);

        if(end.Kind == LinkKind.Inside)
            return new LinkedPath(path, LinkKind.Inside, RelativeName(end.FullPath), link);

        return new LinkedPath(path, end.Kind, null, link);
    }

    // Goes down from the folder through each part of the path; a part that is a link is replaced by where it ends.
    private FollowedPath Walk(string relativePath, int linksBefore)
    {
        var current = _root;
        var firstLink = (string)null;
        var exists = true;
        var parts = TextPieces.NonEmptyPiecesOf(relativePath.AsSpan(), Path.DirectorySeparatorChar);

        for(var i = 0; i < parts.Count; i++)
        {
            if(string.Equals(parts[i], ".", StringComparison.Ordinal))
                continue;

            var next = Path.Combine(current, parts[i]);
            var entry = Resolve(next, linksBefore);

            if(entry.Kind == LinkKind.None)
            {
                current = next;
                exists = entry.Exists;
                continue;
            }

            // an entry that cannot be read is not known to be a link: it is said as unreadable, and no link is named
            if(entry.ReadError != null && firstLink == null)
                return Unreadable(entry.ReadError);

            if(firstLink == null)
                firstLink = next;

            if(entry.Kind != LinkKind.Inside)
                return new FollowedPath { Kind = entry.Kind, Link = firstLink, ByLimit = entry.ByLimit };

            current = entry.FullPath;
            exists = true;
        }

        var kind = firstLink == null ? LinkKind.None : LinkKind.Inside;

        return new FollowedPath { Kind = kind, FullPath = current, Link = firstLink, Exists = exists };
    }

    private FollowedPath Resolve(string entryPath, int linksBefore)
    {
        if(_entries.TryGetValue(entryPath, out var known))
            return known;

        var answer = Look(entryPath, linksBefore);

        if(!answer.ByLimit)
            _entries[entryPath] = answer;

        return answer;
    }

    // One entry whose folder is already its real one: a plain entry, or a link followed one step at a time.
    private FollowedPath Look(string entryPath, int linksBefore)
    {
        var entry = (FileSystemInfo)null;

        try
        {
            var attributes = File.GetAttributes(entryPath);

            if(!attributes.HasFlag(FileAttributes.ReparsePoint))
                return Plain(true);

            // folders kept by OneDrive and similar programs carry the attribute and are ordinary folders
            entry = attributes.HasFlag(FileAttributes.Directory) ? (FileSystemInfo)new DirectoryInfo(entryPath) : new FileInfo(entryPath);

            if(entry.LinkTarget == null)
                return Plain(true);
        }
        catch(FileNotFoundException)
        {
            return Plain(false);
        }
        catch(DirectoryNotFoundException)
        {
            return Plain(false);
        }
        catch(IOException exception)
        {
            return Unreadable(exception.Message);
        }
        catch(UnauthorizedAccessException exception)
        {
            return Unreadable(exception.Message);
        }

        return Followed(entry, linksBefore);
    }

    // An entry known to be a link: its target, one step; a target that cannot be read is an end that cannot be told.
    private FollowedPath Followed(FileSystemInfo link, int linksBefore)
    {
        var target = (FileSystemInfo)null;

        try
        {
            target = link.ResolveLinkTarget(false);
        }
        catch(IOException)
        {
            return Ended(LinkKind.Unknown, false);
        }
        catch(UnauthorizedAccessException)
        {
            return Ended(LinkKind.Unknown, false);
        }

        if(target == null)
            return Ended(LinkKind.Unknown, false);

        if(linksBefore >= _linkLimit)
            return Ended(LinkKind.Unknown, true);

        return Through(Path.TrimEndingDirectorySeparator(Path.GetFullPath(target.FullName)), linksBefore + 1);
    }

    // The target of a link: outside the folder it is not looked at; inside, its own parts are followed the same way.
    private FollowedPath Through(string targetPath, int linksBefore)
    {
        if(!IsAtOrUnder(targetPath))
            return Ended(LinkKind.Outside, false);

        var end = Walk(Path.GetRelativePath(_root, targetPath), linksBefore);

        if(end.Kind == LinkKind.Outside || end.Kind == LinkKind.Unknown)
            return Ended(end.Kind, end.ByLimit);

        if(!end.Exists)
            return Ended(LinkKind.Unknown, false);

        return new FollowedPath { Kind = LinkKind.Inside, FullPath = end.FullPath, Exists = true };
    }

    private static FollowedPath Plain(bool exists)
    {
        return new FollowedPath { Kind = LinkKind.None, Exists = exists };
    }

    private static FollowedPath Unreadable(string readError)
    {
        return new FollowedPath { Kind = LinkKind.Unknown, ReadError = readError };
    }

    private static FollowedPath Ended(LinkKind kind, bool byLimit)
    {
        return new FollowedPath { Kind = kind, ByLimit = byLimit };
    }

    private bool IsAtOrUnder(string fullPath)
    {
        var path = Path.TrimEndingDirectorySeparator(fullPath);

        if(string.Equals(path, _root, _comparison))
            return true;

        var prefix = Path.EndsInDirectorySeparator(_root) ? _root : _root + Path.DirectorySeparatorChar;

        return path.StartsWith(prefix, _comparison);
    }

    private string RelativeName(string fullPath)
    {
        var relative = Path.GetRelativePath(_root, fullPath);

        if(string.Equals(relative, ".", StringComparison.Ordinal))
            return string.Empty;

        return relative.Replace(Path.DirectorySeparatorChar, '/');
    }

    // Paths are compared without regard to case where the file system does not tell them apart (Windows), as the reviews do.
    private static StringComparison PathComparison()
    {
        if(OperatingSystem.IsWindows())
            return StringComparison.OrdinalIgnoreCase;

        return StringComparison.Ordinal;
    }
}