using System;
using System.Collections.Generic;
using System.IO;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// Finds the folder of the SDK that the machine's dotnet would build the repository with, so that its files can be read.
/// </summary>
internal sealed class SdkFolder
{
    private static readonly TimeSpan _timeLimit = TimeSpan.FromMinutes(1);

    private readonly DotnetTool _dotnet;

    public SdkFolder(DotnetTool dotnet)
    {
        _dotnet = dotnet;
    }

    /// <summary>
    /// The folder of the SDK for the repository, or nothing when dotnet cannot be started, says it has no fitting SDK or
    /// does not list it.
    /// </summary>
    public string Find(string repositoryFolder)
    {
        var check = new SdkCheck(_dotnet).Check(repositoryFolder);

        if(check.Problem != null)
            return null;

        var listing = _dotnet.Run(repositoryFolder, new List<string> { "--list-sdks" }, _timeLimit);

        if(listing.ExitCode != 0)
            return null;

        var remaining = listing.Output.AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var line = end < 0 ? remaining : remaining.Slice(0, end);

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);

            var listingLine = line.TrimEnd();
            var separator = listingLine.IndexOf(' ');

            if(separator <= 0 || !listingLine.Slice(0, separator).SequenceEqual(check.Version))
                continue;

            var folder = listingLine.Slice(separator + 1);

            if(folder.Length > 2 && folder[0] == '[' && folder[folder.Length - 1] == ']')
                return Path.Combine(folder.Slice(1, folder.Length - 2).ToString(), check.Version);
        }

        return null;
    }
}