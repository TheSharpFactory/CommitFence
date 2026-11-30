using System;
using System.Security.Cryptography;
using System.Text;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The name a text is kept under in the data folder: 32 hex letters of its hash, so that a path of any length or
/// spelling is one safe file or folder name. A private copy's folder of evidence and of answers are named alike.
/// </summary>
internal static class HashedName
{
    public static string Of(string text)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant().AsSpan(0, 32).ToString();
    }

    public static string OfTreeFolder(string treeFolder)
    {
        return Of(ToolchainPaths.Normalize(treeFolder));
    }
}