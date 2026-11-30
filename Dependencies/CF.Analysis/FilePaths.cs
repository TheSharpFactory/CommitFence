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

    // The same choice as Comparer, for the methods that take a StringComparison.
    public static StringComparison Comparison()
    {
        if(OperatingSystem.IsWindows())
            return StringComparison.OrdinalIgnoreCase;

        return StringComparison.Ordinal;
    }
}