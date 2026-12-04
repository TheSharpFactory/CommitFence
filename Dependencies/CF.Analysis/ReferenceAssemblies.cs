using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace CF.Analysis;

/// <summary>
/// Finds the reference assemblies of the .NET installed on this machine: the assemblies the analysed code is read against.
/// </summary>
/// <remarks>
/// The assemblies of the running program cannot serve, since the product ships as a single file.
/// </remarks>
internal static class ReferenceAssemblies
{
    private static readonly Lazy<InstalledDotnet> _installed = new Lazy<InstalledDotnet>(Locate, LazyThreadSafetyMode.PublicationOnly);

    private static string RootVariable { get; } = "DOTNET_ROOT";

    private static string PacksFolder { get; } = "packs";

    private static string PackFolder { get; } = "Microsoft.NETCore.App.Ref";

    private static string RefFolder { get; } = "ref";

    private static string FrameworkPrefix { get; } = "net";

    private static string PathVariable { get; } = "PATH";

    private static string WindowsExecutable { get; } = "dotnet.exe";

    private static string UnixExecutable { get; } = "dotnet";

    private static string AssemblyPattern { get; } = "*.dll";

    /// <summary>
    /// The reference assemblies of the newest .NET installed on this machine, found once.
    /// </summary>
    /// <returns>The full path of each assembly, in ordinal order.</returns>
    /// <exception cref="SdkNotFoundException">No .NET was found.</exception>
    public static IReadOnlyList<string> Installed()
    {
        var installed = _installed.Value;

        if(installed.Root == null)
            throw new SdkNotFoundException();

        return installed.Assemblies;
    }

    /// <summary>
    /// The installation folder of the .NET whose reference assemblies the analysed code is read against, found once, with
    /// those assemblies.
    /// </summary>
    /// <returns>The folder; null when no .NET was found.</returns>
    public static string InstalledRoot()
    {
        return _installed.Value.Root;
    }

    /// <summary>
    /// The reference assemblies of the newest .NET under one installation folder of the .NET.
    /// </summary>
    /// <remarks>
    /// Versions are compared as numbers: 11.0.0 is newer than 9.0.23.
    /// </remarks>
    /// <param name="dotnetRoot">The folder that holds the <c>packs</c> folder of the .NET.</param>
    /// <returns>The full path of each assembly, in ordinal order; empty when the folder holds no reference pack.</returns>
    public static IReadOnlyList<string> In(string dotnetRoot)
    {
        var pack = NewestFolder(Path.Combine(dotnetRoot, PacksFolder, PackFolder), string.Empty);

        if(pack == null)
            return Array.Empty<string>();

        var framework = NewestFolder(Path.Combine(pack, RefFolder), FrameworkPrefix);

        if(framework == null)
            return Array.Empty<string>();

        var assemblies = new List<string>(Directory.GetFiles(framework, AssemblyPattern));

        assemblies.Sort(StringComparer.Ordinal);

        return assemblies;
    }

    private static InstalledDotnet Locate()
    {
        var variable = Environment.GetEnvironmentVariable(RootVariable);

        if(!string.IsNullOrEmpty(variable))
        {
            var fromVariable = In(variable);

            if(fromVariable.Count > 0)
                return new InstalledDotnet(variable, fromVariable);
        }

        var onPath = FolderOfDotnetOn(Environment.GetEnvironmentVariable(PathVariable));

        if(onPath != null)
        {
            var fromPath = In(onPath);

            if(fromPath.Count > 0)
                return new InstalledDotnet(onPath, fromPath);
        }

        return new InstalledDotnet(null, Array.Empty<string>());
    }

    /// <summary>
    /// The folder of the .NET that the <c>dotnet</c> found on a search path belongs to: where the program really is, so a
    /// <c>dotnet</c> that is a symbolic link (as on Linux and macOS) is followed to its target.
    /// </summary>
    /// <param name="searchPath">The folders to look in, separated as the platform separates a PATH.</param>
    /// <returns>The folder that holds the program, or null when no folder of the search path holds one.</returns>
    public static string FolderOfDotnetOn(string searchPath)
    {
        var executable = OperatingSystem.IsWindows() ? WindowsExecutable : UnixExecutable;
        var rest = searchPath.AsSpan();

        while(rest.Length > 0)
        {
            var end = rest.IndexOf(Path.PathSeparator);
            var folder = end >= 0 ? rest.Slice(0, end) : rest;

            rest = end >= 0 ? rest.Slice(end + 1) : ReadOnlySpan<char>.Empty;

            if(folder.Length == 0)
                continue;

            var program = Path.Combine(folder.ToString(), executable);

            if(File.Exists(program))
                return FolderOfTarget(program);
        }

        return null;
    }

    // The folder of the file a link points to, whatever the number of links in between; the folder of the file itself when it is no link.
    private static string FolderOfTarget(string program)
    {
        var target = File.ResolveLinkTarget(program, true);

        if(target == null)
            return Path.GetDirectoryName(program);

        return Path.GetDirectoryName(target.FullName);
    }

    /// <summary>
    /// The folder under the parent whose name is the prefix and a version number, the newest by number.
    /// </summary>
    /// <param name="parent">The folder whose folders are looked at.</param>
    /// <param name="prefix">What the name of the folder starts with before the version, such as net; empty for none.</param>
    /// <returns>The full path of the folder; null when the parent does not exist or holds none.</returns>
    public static string NewestFolder(string parent, string prefix)
    {
        if(!Directory.Exists(parent))
            return null;

        var newest = (string)null;
        var newestVersion = (Version)null;

        foreach(var folder in Directory.GetDirectories(parent))
        {
            var name = Path.GetFileName(folder);
            var version = VersionOf(name, prefix);

            if(version == null)
                continue;

            if(newest == null || IsNewer(version, name, newestVersion, Path.GetFileName(newest)))
            {
                newest = folder;
                newestVersion = version;
            }
        }

        return newest;
    }

    // A higher version is newer; of two equal versions the one without a pre-release suffix ("-preview.1") is newer.
    private static bool IsNewer(Version version, string name, Version other, string otherName)
    {
        if(version != other)
            return version > other;

        return IsPrerelease(otherName) && !IsPrerelease(name);
    }

    private static bool IsPrerelease(string name)
    {
        return name.AsSpan().Contains('-');
    }

    // The version in a name such as "11.0.0", "net11.0" or "11.0.0-preview.1"; null when the name is not one.
    private static Version VersionOf(string name, string prefix)
    {
        var text = name.AsSpan();

        if(!text.StartsWith(prefix, StringComparison.Ordinal))
            return null;

        text = text.Slice(prefix.Length);

        var dash = text.IndexOf('-');

        if(dash >= 0)
            text = text.Slice(0, dash);

        if(Version.TryParse(text, out var version))
            return version;

        return null;
    }
}