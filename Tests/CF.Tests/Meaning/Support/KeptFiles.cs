using System.IO;
using System.IO.Compression;
using System.Text;
using CF.Languages.CSharp.Toolchain;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// Where the kept answers of a private copy are on disk, and how to read and write one by hand.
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

    public static string ReadJson(string path)
    {
        using(var stream = File.OpenRead(path))
        {
            using(var gzip = new GZipStream(stream, CompressionMode.Decompress))
            {
                using(var reader = new StreamReader(gzip, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }
    }

    public static void WriteJson(string path, string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));

        using(var stream = File.Create(path))
        {
            using(var gzip = new GZipStream(stream, CompressionLevel.Fastest))
            {
                gzip.Write(Encoding.UTF8.GetBytes(json));
            }
        }
    }
}