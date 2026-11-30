using System.IO;
using System.Text;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// Writes the files of a small tree into a folder, from paths relative to it.
/// </summary>
internal static class TreeFiles
{
    public static string BracedIfRule { get; } = /*lang=json,strict*/ """
        {
            "rules": [
                {
                    "id": "TEAM010",
                    "language": "csharp",
                    "for": "if-statement",
                    "severity": "block",
                    "title": "No braces around a single-line if",
                    "where": { "statementsInBody": 1, "bodyFitsOnOneLine": true },
                    "require": { "braces": false }
                }
            ]
        }

        """;

    public static void Write(string folder, string relativePath, string text)
    {
        var path = Path.Combine(folder, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text, new UTF8Encoding(false));
    }
}