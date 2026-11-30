using System;

namespace CF.Analysis;

/// <summary>
/// How the library compares the paths of files.
/// </summary>
internal static class FilePaths
{
    // Paths are compared without regard to case where the file system does not tell them apart (Windows).
    public static StringComparer Comparer()
    {
        if(OperatingSystem.IsWindows())
            return StringComparer.OrdinalIgnoreCase;

        return StringComparer.Ordinal;
    }
}