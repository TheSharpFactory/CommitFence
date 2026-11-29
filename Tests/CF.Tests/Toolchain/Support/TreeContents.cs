using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using CF.Core.Collections;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// What a folder holds, to see that a review left it as it was.
/// </summary>
internal static class TreeContents
{
    /// <summary>
    /// Every file of the tree except the outputs of a build (bin and obj), each with the hash of its content.
    /// </summary>
    public static List<string> OutsideBuildOutputs(string tree)
    {
        var files = new List<string>();

        foreach(var fullPath in Directory.EnumerateFiles(tree, "*", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(tree, fullPath).Replace('\\', '/');

            if(path.Contains("/obj/", StringComparison.Ordinal) || path.Contains("/bin/", StringComparison.Ordinal))
                continue;

            var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(tree, path))));

            files.Add(path + "=" + hash);
        }

        StableSort.Sort(files, string.CompareOrdinal);

        return files;
    }
}