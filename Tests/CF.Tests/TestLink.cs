using System;
using System.IO;

namespace CF.Tests;

/// <summary>
/// Makes a symbolic link to a folder for a test, on a machine that lets a program make one.
/// </summary>
internal static class TestLink
{
    /// <summary>
    /// Makes a symbolic link to a folder.
    /// </summary>
    /// <param name="link">The path of the link to make.</param>
    /// <param name="target">The folder the link leads to.</param>
    /// <returns>True when the link was made; false when the machine does not let a program make a symbolic link.</returns>
    public static bool TryToFolder(string link, string target)
    {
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
}