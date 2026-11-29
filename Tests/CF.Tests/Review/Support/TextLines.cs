using System.Collections.Generic;
using CF.Core.Texts;

namespace CF.Tests.Review.Support;

/// <summary>
/// The lines of a text a test reads, such as what a command printed.
/// </summary>
internal static class TextLines
{
    /// <summary>
    /// The lines of the text that hold at least one character, without their line endings, in order.
    /// </summary>
    public static List<string> NonEmpty(string text)
    {
        var lines = new List<string>();

        foreach(var line in TextPieces.LinesOf(text))
        {
            if(line.Length > 0)
                lines.Add(line);
        }

        return lines;
    }
}