using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;

namespace CF.Adapters.Storage;

/// <summary>
/// Removes private copies in the data folder whose repositories no longer exist.
/// </summary>
public sealed class FilePrivateCopies : IPrivateCopies
{
    private readonly IDataFolder _dataFolder;
    private readonly HashSet<string> _mountedFolders;

    /// <summary>
    /// Creates the cleaner for the machine's data folder.
    /// </summary>
    /// <param name="dataFolder">Where private copies are kept.</param>
    public FilePrivateCopies(IDataFolder dataFolder)
    {
        ArgumentNullException.ThrowIfNull(dataFolder);
        _dataFolder = dataFolder;
    }

    /// <summary>
    /// Creates the cleaner with the mounted folders given, in place of the list the system keeps.
    /// </summary>
    internal FilePrivateCopies(IDataFolder dataFolder, HashSet<string> mountedFolders)
    {
        _dataFolder = dataFolder;
        _mountedFolders = mountedFolders;
    }

    private static string LockFileName { get; } = "lock";

    private static string TreeFolderName { get; } = "tree";

    /// <inheritdoc />
    public IReadOnlyDictionary<string, RepositoryLocation> RemoveGone()
    {
        var rootFolder = _dataFolder.RootFolder;

        if(string.IsNullOrWhiteSpace(rootFolder) || !Directory.Exists(rootFolder))
            return FrozenDictionary<string, RepositoryLocation>.Empty;

        var mountedFolders = _mountedFolders;

        if(mountedFolders == null)
            mountedFolders = MountedFolders.TryRead();

        if(mountedFolders == null)
            return FrozenDictionary<string, RepositoryLocation>.Empty;

        var normalizedRoot = NormalizeFolder(rootFolder);
        var candidates = ReadDirectFolders(normalizedRoot);
        var removed = new Dictionary<string, RepositoryLocation>(StringComparer.Ordinal);

        foreach(var candidate in candidates)
        {
            var normalizedFolder = NormalizeFolder(candidate);
            var isInTheRoot = IsDirectChild(normalizedRoot, normalizedFolder);

            if(isInTheRoot)
                TryRemoveCandidate(normalizedFolder, mountedFolders, removed);
        }

        return removed.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static List<string> ReadDirectFolders(string rootFolder)
    {
        var folders = new List<string>();

        try
        {
            foreach(var folder in Directory.EnumerateDirectories(rootFolder, "*", SearchOption.TopDirectoryOnly))
            {
                folders.Add(folder);
            }
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // An unreadable data folder never fails the caller; keep whatever folders were listed.
        }

        return folders;
    }

    private static void TryRemoveCandidate(string normalizedFolder, HashSet<string> mountedFolders, Dictionary<string, RepositoryLocation> removed)
    {
        if(FolderRemoval.IsLinkOrInaccessible(normalizedFolder) || mountedFolders.Contains(normalizedFolder))
            return;

        var owner = PrivateCopyOwner.TryRead(normalizedFolder);

        if(owner == null)
            return;

        if(!IsRepositoryGone(owner.GitDirectory))
            return;

        var lockPath = Path.Combine(normalizedFolder, LockFileName);
        var lockHandle = TryAcquireLock(lockPath);

        if(lockHandle == null)
            return;

        var contentsRemoved = false;

        using(lockHandle)
        {
            contentsRemoved = RemoveLockedContents(normalizedFolder, mountedFolders, owner);
        }

        if(!contentsRemoved)
            return;

        // the lock file went when its handle closed; a lock a review has made since then is not this code's to delete,
        // and it keeps the folder from being removed
        if(!FolderRemoval.TryDeleteEmptyDirectory(normalizedFolder))
            return;

        removed[Path.Combine(normalizedFolder, TreeFolderName)] = owner;
    }

    private static bool RemoveLockedContents(string normalizedFolder, HashSet<string> mountedFolders, RepositoryLocation owner)
    {
        if(!IsRepositoryGone(owner.GitDirectory))
            return false;

        if(!FolderRemoval.TryDeleteContentsExcept(normalizedFolder, mountedFolders, LockFileName, PrivateCopyOwner.FileName))
            return false;

        return FolderRemoval.TryDeleteFile(Path.Combine(normalizedFolder, PrivateCopyOwner.FileName));
    }

    private static bool IsRepositoryGone(string gitDirectory)
    {
        if(!Path.IsPathFullyQualified(gitDirectory))
            return false;

        var root = Path.GetPathRoot(gitDirectory);

        if(string.IsNullOrEmpty(root) || !Directory.Exists(root))
            return false;

        return FolderRemoval.IsConfirmedMissing(gitDirectory);
    }

    private static string NormalizeFolder(string path)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private static bool IsDirectChild(string normalizedRoot, string normalizedCandidate)
    {
        var parent = Path.GetDirectoryName(normalizedCandidate);

        if(string.IsNullOrEmpty(parent))
            return false;

        var normalizedParent = Path.TrimEndingDirectorySeparator(parent);

        // Windows paths are case-insensitive, so comparing parent directories must ignore case there.
        if(OperatingSystem.IsWindows())
            return string.Equals(normalizedParent, normalizedRoot, StringComparison.OrdinalIgnoreCase);

        return string.CompareOrdinal(normalizedParent, normalizedRoot) == 0;
    }

    private static FileStream TryAcquireLock(string lockPath)
    {
        if(Directory.Exists(lockPath))
            return null;

        if(FolderRemoval.IsExistingLinkOrInaccessible(lockPath))
            return null;

        try
        {
            return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return null;
        }
    }
}