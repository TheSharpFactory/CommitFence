using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// Finds the folder of the SDK that the machine's dotnet would build the repository with, so that its files can be read.
/// </summary>
internal sealed partial class SdkFolder
{
    private static readonly TimeSpan _timeLimit = TimeSpan.FromMinutes(1);

    private readonly DotnetTool _dotnet;

    public SdkFolder(DotnetTool dotnet)
    {
        _dotnet = dotnet;
    }

    [GeneratedRegex(@"^(?<version>\S+) \[(?<folder>.+)\]\s*$")]
    private static partial Regex ListedSdk();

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

            var candidate = ListedSdk().Match(line.TrimEnd('\r').ToString());

            if(candidate.Success && string.CompareOrdinal(candidate.Groups["version"].Value, check.Version) == 0)
                return Path.Combine(candidate.Groups["folder"].Value, check.Version);
        }

        return null;
    }
}