using System;
using System.Collections.Generic;
using System.IO;

namespace CF.Adapters.Storage;

/// <summary>
/// The folders of this machine where another file system is mounted, as the system lists them.
/// </summary>
/// <remarks>
/// On Windows a mounted folder is a reparse point and is seen as a link, so the list is empty there. Elsewhere a mount
/// point looks like any folder, and only the system's list tells. The paths are compared as the system writes them: a
/// data folder reached through a linked folder is not matched.
/// </remarks>
internal static class MountedFolders
{
    /// <summary>
    /// Reads the list, or gives null when the system cannot say: then nobody may assume that a folder is not mounted.
    /// </summary>
    public static HashSet<string> TryRead()
    {
        var mounted = new HashSet<string>(StringComparer.Ordinal);

        if(OperatingSystem.IsWindows())
            return mounted;

        try
        {
            foreach(var drive in DriveInfo.GetDrives())
            {
                mounted.Add(Path.TrimEndingDirectorySeparator(drive.RootDirectory.FullName));
            }
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return null;
        }

        return mounted;
    }
}