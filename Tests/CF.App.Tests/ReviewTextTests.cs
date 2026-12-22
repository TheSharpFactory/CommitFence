using System.Collections.Generic;
using CF.App.Doctor;
using CF.App.Review;
using CF.Core.Code;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// How the text of a hook line and of a review's reason is cut for display.
/// </summary>
public sealed class ReviewTextTests
{
    /// <summary>
    /// A separator between quotes does not start a row, and the rows after the first are indented by the length of the prefix.
    /// </summary>
    [Fact]
    public void QuotedSeparatorsStayOnTheirRowAfterAPrefix()
    {
        var line = new FileLine(3, "  run: echo \"ready; or || not\"; exit 1");

        var rows = new List<FileLine>(HookDisplayRows.For(line, "  run: "));

        Assert.Equal(2, rows.Count);
        Assert.Equal("  run: echo \"ready; or || not\";", rows[0].Text);
        Assert.Equal("       exit 1", rows[1].Text);
    }

    /// <summary>
    /// A long absolute path inside a sentence keeps its last two parts; short paths, relative paths and punctuation stay.
    /// </summary>
    /// <param name="prose">The sentence that names the paths.</param>
    /// <param name="shown">The sentence the screen shows.</param>
    [Theory]
    [InlineData(
        "Could not read C:\\Users\\dev\\repo\\src\\Ledger.cs (denied).",
        "Could not read ...\\src\\Ledger.cs (denied).")]
    [InlineData(
        "No hook in '/home/dev/work/repo/.git', see src/Billing/Invoices/Ledger.cs or /usr/bin/git.",
        "No hook in '.../repo/.git', see src/Billing/Invoices/Ledger.cs or /usr/bin/git.")]
    public void LongAbsolutePathsInProseAreCut(string prose, string shown)
    {
        Assert.Equal(shown, ReasonViewModel.CutPaths(prose));
    }
}