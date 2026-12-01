using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CF.Core.Fixes;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The patch between two texts, compared line by line: where its hunks start and end, and how it shows a last line with no ending.
/// </summary>
public sealed class LinePatchTests
{
    private static string Header { get; } = "diff --git a/F.cs b/F.cs\n--- a/F.cs\n+++ b/F.cs\n";

    /// <summary>
    /// A change in the middle has three lines of context on each side.
    /// </summary>
    [Fact]
    public void AChangeInTheMiddleHasThreeLinesOfContext()
    {
        var after = Numbers(10);

        after[4] = "five";

        var patch = LinePatch.Build("F.cs", Text(Numbers(10)), Text(after));

        Assert.Equal(Header + "@@ -2,7 +2,7 @@\n 2\n 3\n 4\n-5\n+five\n 6\n 7\n 8\n", patch);
    }

    /// <summary>
    /// Two changes with six lines between them are one hunk; with seven between them, two.
    /// </summary>
    [Fact]
    public void TwoChangesSixLinesApartAreOneHunkAndSevenApartAreTwo()
    {
        var sixApart = Numbers(20);
        var sevenApart = Numbers(20);

        sixApart[3] = "a";
        sixApart[10] = "b";
        sevenApart[3] = "a";
        sevenApart[11] = "b";

        Assert.Equal(1, CountOf(LinePatch.Build("F.cs", Text(Numbers(20)), Text(sixApart)), "@@ -"));
        Assert.Equal(2, CountOf(LinePatch.Build("F.cs", Text(Numbers(20)), Text(sevenApart)), "@@ -"));
    }

    /// <summary>
    /// Two changes far apart are two hunks, each with its own range.
    /// </summary>
    [Fact]
    public void TwoFarChangesAreTwoHunks()
    {
        var after = Numbers(30);

        after[3] = "a";
        after[19] = "b";

        var patch = LinePatch.Build("F.cs", Text(Numbers(30)), Text(after));

        Assert.Equal(2, CountOf(patch, "@@ -"));
        Assert.Contains("@@ -1,7 +1,7 @@", patch, StringComparison.Ordinal);
        Assert.Contains("@@ -17,7 +17,7 @@", patch, StringComparison.Ordinal);
    }

    /// <summary>
    /// A line added after a last line with no ending shows that last line as changed, with git's mark.
    /// </summary>
    [Fact]
    public void ALineAddedAfterALastLineWithNoNewlineIsMarked()
    {
        var patch = LinePatch.Build("F.cs", "a\nb", "a\nb\nc");

        Assert.Equal(Header + "@@ -1,2 +1,3 @@\n a\n-b\n\\ No newline at end of file\n+b\n+c\n\\ No newline at end of file\n", patch);
    }

    /// <summary>
    /// A fix that changes only the line endings has an empty patch.
    /// </summary>
    [Fact]
    public void AChangeOfLineEndingsOnlyHasAnEmptyPatch()
    {
        Assert.Equal(string.Empty, LinePatch.Build("F.cs", "a\r\nb\r\n", "a\nb\n"));
        Assert.Equal(string.Empty, LinePatch.Build("F.cs", "a\nb", "a\nb\n"));
    }

    private static int CountOf(string text, string part)
    {
        var count = 0;
        var rest = text.AsSpan();

        while(true)
        {
            var at = rest.IndexOf(part, StringComparison.Ordinal);

            if(at < 0)
                return count;

            count++;
            rest = rest.Slice(at + part.Length);
        }
    }

    // the numbers 1 to count, a line each
    private static List<string> Numbers(int count)
    {
        var lines = new List<string>();

        for(var i = 1; i <= count; i++)
        {
            lines.Add(i.ToString(CultureInfo.InvariantCulture));
        }

        return lines;
    }

    private static string Text(List<string> lines)
    {
        var text = new StringBuilder();

        foreach(var line in lines)
        {
            text.Append(line).Append('\n');
        }

        return text.ToString();
    }
}