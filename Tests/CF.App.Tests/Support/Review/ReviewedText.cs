using System.Collections.Generic;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The text of a source file as a review shows it: a comment on each line.
/// </summary>
internal static class ReviewedText
{
    public static string CommentLines(string text, int count)
    {
        var lines = new List<string>();

        for(var number = 1; number <= count; number++)
        {
            lines.Add($"// {text} {number}");
        }

        return string.Join('\n', lines);
    }
}