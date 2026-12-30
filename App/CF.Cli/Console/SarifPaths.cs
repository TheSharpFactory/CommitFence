using System;
using System.Collections.Generic;
using CF.Core.Texts;

namespace CF.Cli.Console;

/// <summary>Names the files of a review in a SARIF report, by their location in the repository.</summary>
internal static class SarifPaths
{
    /// <summary>
    /// The path of a file as a URI relative to the repository, with '/' separators and every part percent-encoded, or null
    /// when the file is not given relative to the repository. The review's paths come as git gives them, so a backslash is
    /// a character of a name and is never read as a separator, and no path is compared with the folder of this machine.
    /// </summary>
    public static string RelativeUri(string file)
    {
        if(IsAbsolute(file))
            return null;

        var parts = new List<string>();
        var remaining = file.AsSpan();

        while(remaining.Length > 0)
        {
            var part = TextPieces.TakeNext(ref remaining, '/');

            if(part.Length > 0 && !part.SequenceEqual("."))
                parts.Add(part.ToString());
        }

        if(parts.Count == 0 || parts.Contains(".."))
            return null;

        var escaped = new List<string>();

        foreach(var part in parts)
        {
            escaped.Add(Uri.EscapeDataString(part));
        }

        return string.Join('/', escaped);
    }

    private static bool IsAbsolute(string file)
    {
        if(file.StartsWith('/') || file.StartsWith(@"\\", StringComparison.Ordinal))
            return true;

        return file.Length > 1 && char.IsAsciiLetter(file[0]) && file[1] == ':';
    }
}