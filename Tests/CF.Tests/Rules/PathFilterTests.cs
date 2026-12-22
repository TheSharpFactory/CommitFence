using CF.Core.Structure;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Path patterns used by rules and module selectors.
/// </summary>
public sealed class PathFilterTests
{
    /// <summary>
    /// A recursive folder wildcard can reach a later folder when the first candidate fails.
    /// </summary>
    [Fact]
    public void MixedWildcardsCanUseALaterFolder()
    {
        var patterns = new string[] { "src/**/Features/*/Handler?.cs" };

        Assert.True(PathFilter.Matches(patterns, "src/Features/Orders/legacy/Features/Billing/Handler1.cs"));
        Assert.False(PathFilter.Matches(patterns, "src/Features/Orders/legacy/Billing/Handler1.cs"));
    }

    /// <summary>
    /// A recursive folder wildcard may be empty and only ends at a folder boundary.
    /// </summary>
    [Fact]
    public void RecursiveFolderWildcardDoesNotConsumePartOfAFileName()
    {
        var patterns = new string[] { "**/Widget.cs" };

        Assert.True(PathFilter.Matches(patterns, "Widget.cs"));
        Assert.False(PathFilter.Matches(patterns, "src/RecentWidget.cs"));
    }

    /// <summary>
    /// A double star can cross directories even without a trailing separator.
    /// </summary>
    [Fact]
    public void DoubleStarBeforeAnExtensionCrossesDirectories()
    {
        var patterns = new string[] { "src/**.cs" };

        Assert.True(PathFilter.Matches(patterns, "src/Features/Billing/Invoice.cs"));
        Assert.False(PathFilter.Matches(patterns, "src/Features/Billing/Invoice.cs.bak"));
    }

    /// <summary>
    /// Literal alternatives preserve punctuation and case while accepting either separator.
    /// </summary>
    [Fact]
    public void LiteralPatternsPreservePunctuationAndCase()
    {
        var patterns = new string[] { "src/Current.cs", @"src\Archive/[Draft]+(v2).cs" };

        Assert.True(PathFilter.Matches(patterns, @"src/Archive\[Draft]+(v2).cs"));
        Assert.False(PathFilter.Matches(patterns, "src/Archive/Draft(v2).cs"));
        Assert.False(PathFilter.Matches(patterns, "src/archive/[Draft]+(v2).cs"));
    }

    /// <summary>
    /// A question mark takes exactly one nonseparator character.
    /// </summary>
    [Fact]
    public void QuestionMarkMatchesOneCharacterWithinAFileName()
    {
        var patterns = new string[] { "src/File?Notes.cs" };

        Assert.True(PathFilter.Matches(patterns, "src/File1Notes.cs"));
        Assert.False(PathFilter.Matches(patterns, "src/FileNotes.cs"));
        Assert.False(PathFilter.Matches(patterns, "src/File12Notes.cs"));
        Assert.False(PathFilter.Matches(patterns, "src/File/Notes.cs"));
    }

    /// <summary>
    /// A module folder selector accepts matching files under its folder.
    /// </summary>
    [Fact]
    public void ModuleFolderSelectorUsesPathWildcards()
    {
        var selector = new ModuleSelector(ModuleSelectorKind.Folder, @"src\Billing\**\Invoice?.cs");

        Assert.True(selector.Matches("Example.Billing", "Example", "src/Billing/Archive/Invoice1.cs"));
        Assert.False(selector.Matches("Example.Billing", "Example", "src/BillingExtra/Archive/Invoice1.cs"));
    }
}