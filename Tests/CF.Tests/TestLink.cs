using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Ports;

namespace CF.Tests;

/// <summary>
/// Makes links for a test: a link to a folder on every system, a symbolic link to a file where the machine lets a program
/// make one.
/// </summary>
internal static class TestLink
{
    private static TimeSpan TimeLimit { get; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Makes a link to a folder: a junction on Windows, which needs no privilege, a symbolic link elsewhere.
    /// </summary>
    /// <param name="link">The path of the link to make.</param>
    /// <param name="target">The folder the link leads to.</param>
    /// <returns>True when the link was made.</returns>
    public static bool TryFolderLink(string link, string target)
    {
        if(OperatingSystem.IsWindows())
            return TryJunction(link, target);

        try
        {
            Directory.CreateSymbolicLink(link, target);

            return true;
        }
        catch(IOException)
        {
            return false;
        }
        catch(UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Makes a symbolic link to a file.
    /// </summary>
    /// <param name="link">The path of the link to make.</param>
    /// <param name="target">The file the link leads to.</param>
    /// <returns>True when the link was made; false when the machine does not let a program make a symbolic link.</returns>
    public static bool TryToFile(string link, string target)
    {
        try
        {
            File.CreateSymbolicLink(link, target);

            return true;
        }
        catch(IOException)
        {
            return false;
        }
        catch(UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Removes a link the test made, and nothing it leads to.
    /// </summary>
    /// <param name="link">The path of the link.</param>
    public static void Remove(string link)
    {
        var attributes = (FileAttributes)0;

        try
        {
            attributes = File.GetAttributes(link);
        }
        catch(FileNotFoundException)
        {
            return;
        }
        catch(DirectoryNotFoundException)
        {
            return;
        }

        // Windows removes a link to a folder as a folder; elsewhere every symbolic link is removed as a file
        if(OperatingSystem.IsWindows() && attributes.HasFlag(FileAttributes.Directory))
        {
            Directory.Delete(link, false);
        }
        else
        {
            File.Delete(link);
        }
    }

    private static bool TryJunction(string link, string target)
    {
        var result = new ProcessRunner().Run(new ProcessRequest
        {
            FileName = "cmd",
            Arguments = new List<string> { "/c", "mklink", "/J", link, target },
            TimeLimit = TimeLimit
        });

        return result.ExitCode == 0 && Directory.Exists(link);
    }
}