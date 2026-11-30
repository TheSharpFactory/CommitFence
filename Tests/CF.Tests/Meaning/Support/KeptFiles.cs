using System.IO;
using CF.Languages.CSharp.Toolchain;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// Where the answers that older versions kept for a private copy are on disk.
/// </summary>
internal static class KeptFiles
{
    public static string FolderOf(string dataFolder, string treeFolder)
    {
        return Path.Combine(dataFolder, "csharp", "answers", HashedName.OfTreeFolder(treeFolder));
    }

    public static string FileOf(string dataFolder, string treeFolder, string key)
    {
        return Path.Combine(FolderOf(dataFolder, treeFolder), key + ".json.gz");
    }
}