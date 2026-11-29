using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using CF.Adapters.Texts;
using CF.Adapters.Updates;
using CF.Core.Ports;
using CF.Core.Setup;

namespace CF.Adapters.Machine;

/// <summary>Reads executable paths and versions without starting a configured program. The running program's own version is given.</summary>
public sealed class DoctorMachine : IDoctorMachine
{
    private readonly IFileSystem _files;
    private readonly string _ownVersion;

    /// <summary>
    /// Creates the reader.
    /// </summary>
    /// <param name="files">The files of the machine.</param>
    /// <param name="ownVersion">The version of the running program, as the build wrote it.</param>
    public DoctorMachine(IFileSystem files, string ownVersion)
    {
        _files = files;
        _ownVersion = ownVersion;
    }

    /// <inheritdoc />
    public string ProgramPath { get; } = Path.Combine(AppContext.BaseDirectory, InstallLocation.CommandLineName + (OperatingSystem.IsWindows() ? ".exe" : string.Empty));

    /// <inheritdoc />
    public string FindOnPath(string name)
    {
        var suffixes = ReadSuffixes();
        var path = Environment.GetEnvironmentVariable("PATH");

        if(path == null)
            path = string.Empty;

        foreach(var entry in TextPieces.NonEmptyPiecesOf(path, Path.PathSeparator))
        {
            var folder = entry.Trim('"');

            if(!Path.IsPathFullyQualified(folder))
                continue;

            foreach(var suffix in suffixes)
            {
                var candidate = Path.Combine(folder, name + suffix);

                if(IsExecutable(candidate))
                    return candidate;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public bool SamePath(string left, string right)
    {
        // Windows names a file in any letter case; other systems tell the cases apart.
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        return string.Equals(_files.ResolveRealPath(left), _files.ResolveRealPath(right), comparison);
    }

    /// <inheritdoc />
    public string ReadVersion(string path)
    {
        var running = Environment.ProcessPath;

        if(running != null && SamePath(path, running) && SamePath(running, ProgramPath))
            return OwnVersionText();

        var version = FileVersionInfo.GetVersionInfo(path);

        if(version.ProductName == "CommitFence" || version.ProductName == InstallLocation.CommandLineName || version.ProductName == "CF.Meaning")
            return version.ProductVersion;

        return null;
    }

    /// <inheritdoc />
    public bool IsExecutable(string path)
    {
        return _files.IsExecutable(path);
    }

    /// <summary>
    /// The endings a program file may have: on Windows those the system names, one for each entry (an empty entry is an
    /// empty ending); elsewhere none.
    /// </summary>
    private static List<string> ReadSuffixes()
    {
        var extensions = string.Empty;

        if(OperatingSystem.IsWindows())
        {
            extensions = Environment.GetEnvironmentVariable("PATHEXT");

            if(extensions == null)
                extensions = ".COM;.EXE;.BAT;.CMD";
        }

        var suffixes = new List<string>();
        var remaining = extensions.AsSpan();
        var more = true;

        while(more)
        {
            var end = remaining.IndexOf(';');
            var entry = end < 0 ? remaining : remaining.Slice(0, end);

            more = end >= 0;
            remaining = more ? remaining.Slice(end + 1) : ReadOnlySpan<char>.Empty;
            suffixes.Add(entry.Trim().ToString());
        }

        return suffixes;
    }

    private string OwnVersionText()
    {
        var version = ProductVersion.TryParseOwn(_ownVersion);

        if(version == null)
            return null;

        return version.ToString();
    }
}