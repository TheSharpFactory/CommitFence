using System;
using System.Collections.Generic;
using System.IO;

namespace CF.Adapters.Storage;

/// <summary>
/// Detects links, junctions and mount points and removes folders without following links or failing on read-only files.
/// </summary>
internal static class FolderRemoval
{
    public static bool IsLinkOrInaccessible(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);

            return IsReparsePointOrLink(attributes, path);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return true;
        }
    }

    public static bool IsExistingLinkOrInaccessible(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);

            return IsReparsePointOrLink(attributes, path);
        }
        catch(FileNotFoundException)
        {
            return false;
        }
        catch(DirectoryNotFoundException)
        {
            return false;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>
    /// Whether nothing is at the path, for certain. A path that cannot be asked about (no permission to look below one
    /// of its folders, a device that does not answer) may still be there, and is not missing.
    /// </summary>
    public static bool IsConfirmedMissing(string path)
    {
        try
        {
            File.GetAttributes(path);

            return false;
        }
        catch(FileNotFoundException)
        {
            return true;
        }
        catch(DirectoryNotFoundException)
        {
            return true;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Deletes what the folder holds except the two named files. It stops, and says false, at the first thing it cannot
    /// delete and at a folder where another file system is mounted: that one is not the copy's to delete.
    /// </summary>
    public static bool TryDeleteContentsExcept(string folder, HashSet<string> mountedFolders, string preservedFileOne, string preservedFileTwo)
    {
        try
        {
            var entries = Directory.EnumerateFileSystemEntries(folder);

            foreach(var entry in entries)
            {
                var name = Path.GetFileName(entry);

                if(IsSameEntryName(name, preservedFileOne) || IsSameEntryName(name, preservedFileTwo))
                    continue;

                DeleteEntry(entry, mountedFolders);
            }

            return true;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static bool TryDeleteFile(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);

            if((attributes & FileAttributes.Directory) != 0)
                return false;

            var isLink = IsReparsePointOrLink(attributes, path);

            ClearReadOnlyIfNeeded(path, attributes, isLink);
            File.Delete(path);

            return true;
        }
        catch(FileNotFoundException)
        {
            return true;
        }
        catch(DirectoryNotFoundException)
        {
            return true;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static bool TryDeleteEmptyDirectory(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);

            if((attributes & FileAttributes.Directory) == 0)
                return false;

            if(IsReparsePointOrLink(attributes, path))
                return false;

            ClearReadOnlyIfNeeded(path, attributes, false);
            Directory.Delete(path, false);

            return true;
        }
        catch(DirectoryNotFoundException)
        {
            return true;
        }
        catch(FileNotFoundException)
        {
            return true;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void DeleteEntry(string path, HashSet<string> mountedFolders)
    {
        var attributes = File.GetAttributes(path);
        var isDirectory = (attributes & FileAttributes.Directory) != 0;
        var isLink = IsReparsePointOrLink(attributes, path);

        if(isLink)
        {
            DeleteLink(path, attributes, isDirectory);
            return;
        }

        if(isDirectory)
        {
            DeleteDirectory(path, attributes, mountedFolders);
            return;
        }

        ClearReadOnlyIfNeeded(path, attributes, false);
        File.Delete(path);
    }

    private static void DeleteLink(string path, FileAttributes attributes, bool isDirectory)
    {
        ClearReadOnlyIfNeeded(path, attributes, true);

        if(isDirectory)
        {
            Directory.Delete(path, false);
        }
        else
        {
            File.Delete(path);
        }
    }

    private static void DeleteDirectory(string path, FileAttributes attributes, HashSet<string> mountedFolders)
    {
        if(mountedFolders.Contains(Path.TrimEndingDirectorySeparator(path)))
            throw new IOException("Another file system is mounted inside the private copy: " + path);

        ClearReadOnlyIfNeeded(path, attributes, false);

        foreach(var entry in Directory.EnumerateFileSystemEntries(path))
        {
            DeleteEntry(entry, mountedFolders);
        }

        Directory.Delete(path, false);
    }

    private static void ClearReadOnlyIfNeeded(string path, FileAttributes attributes, bool isLink)
    {
        if((attributes & FileAttributes.ReadOnly) == 0)
            return;

        if(isLink && !OperatingSystem.IsWindows())
            return;

        File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
    }

    private static bool IsReparsePointOrLink(FileAttributes attributes, string path)
    {
        if((attributes & FileAttributes.ReparsePoint) != 0)
            return true;

        var isDirectory = (attributes & FileAttributes.Directory) != 0;

        if(isDirectory)
            return new DirectoryInfo(path).LinkTarget != null;

        return new FileInfo(path).LinkTarget != null;
    }

    private static bool IsSameEntryName(string actualName, string expectedName)
    {
        // Windows directory entries are case-insensitive, so matching a preserved file name must ignore case there.
        if(OperatingSystem.IsWindows())
            return string.Equals(actualName, expectedName, StringComparison.OrdinalIgnoreCase);

        return string.CompareOrdinal(actualName, expectedName) == 0;
    }
}