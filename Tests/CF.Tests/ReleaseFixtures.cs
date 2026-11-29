using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CF.Adapters.Updates;
using CF.Core.Updates;
using CF.Tests.Wire;

namespace CF.Tests;

/// <summary>
/// What the update tests build: an installed program in a folder, a release in a feed, and the packages in between.
/// </summary>
internal static class ReleaseFixtures
{
    public static string NewVersionTag { get; } = "v9.0.0.0";

    public static string Program(string name)
    {
        return OperatingSystem.IsWindows() ? name + ".exe" : name;
    }

    /// <summary>
    /// An installed release in a folder: the command line, the analyzers, the licences, a file of the user's, and, for the
    /// full download, the app.
    /// </summary>
    public static InstallLocation CreateInstall(string folder, PackageKind kind)
    {
        Directory.CreateDirectory(Path.Combine(folder, "licenses"));
        Directory.CreateDirectory(Path.Combine(folder, "analyzers"));
        File.WriteAllText(Path.Combine(folder, Program("commitfence")), "old cli");
        File.WriteAllText(Path.Combine(folder, "analyzers", "CF.Meaning.dll"), "old analyzer");
        File.WriteAllText(Path.Combine(folder, "LICENSE"), "old license");
        File.WriteAllText(Path.Combine(folder, "licenses", "Old.txt"), "old");
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "mine");
        if(kind == PackageKind.App)
            File.WriteAllText(Path.Combine(folder, Program("commitfenceapp")), "old app");

        var running = Program(kind == PackageKind.App ? "commitfenceapp" : "commitfence");

        return new InstallLocation { Folder = folder, Executable = Path.Combine(folder, running), Kind = kind };
    }

    /// <summary>
    /// The text of GitHub's answer for the latest release, with the downloads of every kind and system.
    /// </summary>
    public static string ComposeReleaseJson(string tag, string packageName, bool withChecksums, string body = "Better things.")
    {
        var assets = new List<ReleaseAssetWire>
        {
            new ReleaseAssetWire(packageName, LocalFeed.Address + packageName),
            new ReleaseAssetWire("other-download.zip", LocalFeed.Address + "other-download.zip")
        };

        if(withChecksums)
        {
            assets.Add(new ReleaseAssetWire("SHA256SUMS.txt", LocalFeed.Address + "SHA256SUMS.txt"));
            assets.Add(new ReleaseAssetWire("SHA256SUMS.txt.sig", LocalFeed.Address + "SHA256SUMS.txt.sig"));
        }

        var release = new ReleaseWire(tag, "https://github.com/TheSharpFactory/CommitFence/releases/tag/" + tag, body, assets);

        return JsonSerializer.Serialize(release, WireJsonContext.Default.ReleaseWire);
    }

    /// <summary>
    /// Builds a package (.zip or .tar.gz by its name) with the new files, puts it, its SHA256SUMS.txt and that file's
    /// signature (by the test key) in the feed; a wrong hash makes a damaged download. The release GitHub would describe
    /// is written as latest.json, and what the program reads from it is returned.
    /// </summary>
    public static ReleaseInfo PublishPackage(LocalFeed feed, string packageName, PackageKind kind, string wrongHash)
    {
        var source = Path.Combine(feed.Folder, "package-source-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(Path.Combine(source, "licenses"));
        Directory.CreateDirectory(Path.Combine(source, "analyzers"));
        File.WriteAllText(Path.Combine(source, Program("commitfence")), "new cli");
        File.WriteAllText(Path.Combine(source, "analyzers", "CF.Meaning.dll"), "new analyzer");
        File.WriteAllText(Path.Combine(source, "LICENSE"), "new license");
        File.WriteAllText(Path.Combine(source, "THIRD-PARTY-NOTICES.md"), "new notices");
        File.WriteAllText(Path.Combine(source, "licenses", "New.txt"), "new");
        if(kind == PackageKind.App)
            File.WriteAllText(Path.Combine(source, Program("commitfenceapp")), "new app");

        var package = Path.Combine(feed.Folder, "package-" + Guid.NewGuid().ToString("N"));

        Pack(source, package, packageName);
        Directory.Delete(source, true);

        var bytes = File.ReadAllBytes(package);

        File.Delete(package);
        var hash = wrongHash == null ? Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() : wrongHash;

        feed.Write(packageName, bytes);
        var checksums = Encoding.UTF8.GetBytes($"{new string('c', 64)}  other-download.zip\n{hash}  {packageName}\n");

        feed.Write("SHA256SUMS.txt", checksums);
        feed.Write("SHA256SUMS.txt.sig", TestSigning.Sign(checksums));
        feed.Write("latest.json", ComposeReleaseJson(NewVersionTag, packageName, true));

        return new ReleaseInfo
        {
            Version = new Version(9, 0, 0, 0),
            PackageName = packageName,
            PackageUri = new Uri(LocalFeed.Address + packageName),
            ChecksumsUri = new Uri(LocalFeed.Address + "SHA256SUMS.txt"),
            SignatureUri = new Uri(LocalFeed.Address + "SHA256SUMS.txt.sig")
        };
    }

    public static void Pack(string source, string package, string packageName)
    {
        if(packageName.EndsWith(".tar.gz", StringComparison.Ordinal))
        {
            using(var file = File.Create(package))
            {
                using(var gzip = new GZipStream(file, CompressionLevel.Fastest))
                {
                    TarFile.CreateFromDirectory(source, gzip, false);
                }
            }
        }
        else
        {
            ZipFile.CreateFromDirectory(source, package);
        }
    }

    /// <summary>
    /// An installation of the release into the install folder over version 1.0; the progress and the cancellation may be
    /// null.
    /// </summary>
    public static UpdateInstallRequest InstallRequest(ReleaseInfo release, InstallLocation install, IProgress<UpdateProgress> progress, UpdateCancellation cancellation)
    {
        return new UpdateInstallRequest
        {
            Release = release,
            Location = install,
            CurrentVersion = new Version(1, 0),
            Progress = progress,
            Cancellation = cancellation
        };
    }

    /// <summary>
    /// The installer of a request, reading the feed through the handler and trusting the tests' signing key.
    /// </summary>
    public static UpdateInstaller CreateInstaller(HttpMessageHandler handler, UpdateInstallRequest request)
    {
        return new UpdateInstaller(new HttpClient(handler), request) { TrustedKey = TestSigning.PublicKey };
    }

    /// <summary>
    /// Every file under the folder, by its path from the folder with forward slashes, with its bytes: what a folder holds, to
    /// compare before and after.
    /// </summary>
    public static Dictionary<string, string> Snapshot(string folder)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach(var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            files[Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '/')] = Convert.ToHexString(HashOf(file));
        }

        return files;
    }

    private static byte[] HashOf(string file)
    {
        // a file that another copy holds exclusively (its lock) cannot be read: it counts as one of its own
        try
        {
            using(var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                return SHA256.HashData(stream);
        }
        catch(IOException)
        {
            return Encoding.UTF8.GetBytes("held open");
        }
    }

    public static List<string> ListFolder(string folder)
    {
        var names = new List<string>();

        foreach(var entry in Directory.EnumerateFileSystemEntries(folder))
        {
            names.Add(Path.GetFileName(entry));
        }

        names.Sort(StringComparer.Ordinal);
        return names;
    }
}