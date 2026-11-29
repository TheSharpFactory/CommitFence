using System;
using CF.Core.Texts;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// Line numbers in a source text that a test wrote.
/// </summary>
internal static class MeaningSourceLines
{
    public static int FirstContaining(string source, string marker)
    {
        var lines = TextPieces.PiecesOf(source, '\n');

        for(var i = 0; i < lines.Count; i++)
        {
            if(lines[i].Contains(marker, StringComparison.Ordinal))
                return i + 1;
        }

        return 0;
    }
}