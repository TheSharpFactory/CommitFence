using CF.App.Parts;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// How a file's path is cut to the width the screen gives it.
/// </summary>
public sealed class PathCutTests
{
    private static string Path { get; } = "src/Billing/Invoices/Ledger.cs";

    // Eight units a character: the width in units is the count of characters times eight.
    private static double Measure(string text, bool bold)
    {
        return text.Length * 8;
    }

    /// <summary>
    /// The path is cut at folder boundaries from the left, and the name stays whole until nothing else fits.
    /// </summary>
    /// <param name="width">The width given to the path, in units.</param>
    /// <param name="folders">The folders that are left, with the cut marked by an ellipsis.</param>
    /// <param name="name">The file name that is left.</param>
    [Theory]
    [InlineData(1000, "src/Billing/Invoices/", "Ledger.cs")]
    [InlineData(30 * 8, "src/Billing/Invoices/", "Ledger.cs")]
    [InlineData(29 * 8, "…/Billing/Invoices/", "Ledger.cs")]
    [InlineData(27 * 8, "…/Invoices/", "Ledger.cs")]
    [InlineData(19 * 8, "…/", "Ledger.cs")]
    [InlineData(10 * 8, "", "Ledger.cs")]
    [InlineData(7 * 8, "", "Ledger…")]
    public void ThePathIsCutAtFolderBoundariesFromTheLeftAndTheNameStaysWholeUntilNothingElseFits(double width, string folders, string name)
    {
        var parts = PathCut.Fit(Path, width, Measure);

        Assert.Equal(folders, parts.Folders);
        Assert.Equal(name, parts.Name);
    }
}