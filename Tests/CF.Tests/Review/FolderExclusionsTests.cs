using System;
using System.IO;
using CF.Core.Rules;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The folders a review leaves out: literal folder paths and folders at any depth, matched on whole path segments.
/// </summary>
public sealed class FolderExclusionsTests
{
    private static string Parent { get; } = Path.Combine(Path.GetTempPath(), "cf-exclusions");

    private static string Repository { get; } = Path.Combine(Parent, "repo");

    /// <summary>
    /// A literal pattern leaves out its folder and everything under it, but not a folder of the same name deeper down.
    /// </summary>
    [Fact]
    public void ALiteralFolderLeavesOutItsFilesAndDescendants()
    {
        var exclusions = Exclusions("build");

        Assert.True(exclusions.ExcludesFile("build/a.cs"));
        Assert.True(exclusions.ExcludesFile("build/x/y/b.cs"));
        Assert.False(exclusions.ExcludesFile("src/build/a.cs"));
        Assert.False(exclusions.ExcludesFile("src/a.cs"));
    }

    /// <summary>
    /// A pattern matches whole segments only: a longer folder name and a file of the same name are kept.
    /// </summary>
    [Fact]
    public void APatternMatchesWholeSegmentsAndNeverAFile()
    {
        var exclusions = Exclusions("build", "src/gen");

        Assert.False(exclusions.ExcludesFile("builds/a.cs"));
        Assert.False(exclusions.ExcludesFile("prebuild/a.cs"));
        Assert.False(exclusions.ExcludesFile("build"));
        Assert.False(exclusions.ExcludesFile("src/gen"));
        Assert.False(exclusions.ExcludesFile("src/generated/a.cs"));
    }

    /// <summary>
    /// A nested literal pattern is anchored at the repository's top folder.
    /// </summary>
    [Fact]
    public void ANestedLiteralFolderIsAnchoredAtTheTop()
    {
        var exclusions = Exclusions("src/gen");

        Assert.True(exclusions.ExcludesFile("src/gen/a.cs"));
        Assert.True(exclusions.ExcludesFile("src/gen/deep/a.cs"));
        Assert.False(exclusions.ExcludesFile("gen/a.cs"));
        Assert.False(exclusions.ExcludesFile("lib/src/gen/a.cs"));
    }

    /// <summary>
    /// A pattern that starts with <c>**/</c> names its folder at any depth, the top folder included.
    /// </summary>
    [Fact]
    public void ARecursivePatternMatchesAtAnyDepth()
    {
        var exclusions = Exclusions("**/out", "**/a/b");

        Assert.True(exclusions.ExcludesFile("out/a.cs"));
        Assert.True(exclusions.ExcludesFile("x/out/a.cs"));
        Assert.True(exclusions.ExcludesFile("x/y/out/z/a.cs"));
        Assert.True(exclusions.ExcludesFile("a/b/c.cs"));
        Assert.True(exclusions.ExcludesFile("x/a/b/c.cs"));
        Assert.False(exclusions.ExcludesFile("x/outs/a.cs"));
        Assert.False(exclusions.ExcludesFile("a/x/b/c.cs"));
        Assert.False(exclusions.ExcludesFile("x/out"));
    }

    /// <summary>
    /// Back slashes count as forward slashes and a trailing slash is ignored.
    /// </summary>
    [Fact]
    public void SlashesAreNormalizedAndATrailingSlashIsIgnored()
    {
        var exclusions = Exclusions("src\\gen\\", "**/tmp/");

        Assert.True(exclusions.ExcludesFile("src/gen/a.cs"));
        Assert.True(exclusions.ExcludesFile("x/tmp/a.cs"));
    }

    /// <summary>
    /// No patterns leave nothing out: there is no folder left out by default.
    /// </summary>
    [Fact]
    public void NoPatternsLeaveNothingOut()
    {
        var exclusions = Exclusions();

        Assert.False(exclusions.ExcludesFile("bin/a.cs"));
        Assert.False(exclusions.ExcludesFile("obj/a.cs"));
        Assert.False(exclusions.ExcludesFile("a.cs"));
        Assert.False(exclusions.ExcludesFolder(Path.Combine(Repository, "bin")));
    }

    /// <summary>
    /// An absolute folder is matched relative to the repository's top folder, with or without a trailing separator.
    /// </summary>
    [Fact]
    public void AnAbsoluteFolderIsMatchedFromTheTop()
    {
        var exclusions = Exclusions("build", "**/obj");

        Assert.True(exclusions.ExcludesFolder(Path.Combine(Repository, "build")));
        Assert.True(exclusions.ExcludesFolder(Path.Combine(Repository, "build", "x") + Path.DirectorySeparatorChar));
        Assert.True(exclusions.ExcludesFolder(Path.Combine(Repository, "src", "App", "obj")));
        Assert.False(exclusions.ExcludesFolder(Path.Combine(Repository, "src", "build")));
        Assert.False(exclusions.ExcludesFolder(Repository));
    }

    /// <summary>
    /// A folder outside the repository never matches, a sibling folder whose name starts like the repository's included.
    /// </summary>
    [Fact]
    public void AFolderOutsideTheRepositoryNeverMatches()
    {
        var exclusions = Exclusions("build", "**/build");

        Assert.False(exclusions.ExcludesFolder(Path.Combine(Parent, "build")));
        Assert.False(exclusions.ExcludesFolder(Path.Combine(Parent, "repo2", "build")));
        Assert.False(exclusions.ExcludesFolder(Path.Combine(Parent, "other", "build", "x")));
    }

    /// <summary>
    /// Case tells paths apart except on Windows, as the file system of the machine does.
    /// </summary>
    [Fact]
    public void CaseCountsExceptOnWindows()
    {
        var exclusions = Exclusions("Build", "**/Obj");
        var windows = OperatingSystem.IsWindows();

        Assert.Equal(windows, exclusions.ExcludesFile("build/a.cs"));
        Assert.Equal(windows, exclusions.ExcludesFile("src/obj/a.cs"));
        Assert.Equal(windows, exclusions.ExcludesFolder(Path.Combine(Repository.ToUpperInvariant(), "Build")));
        Assert.True(exclusions.ExcludesFile("Build/a.cs"));
    }

    private static FolderExclusions Exclusions(params string[] patterns)
    {
        return new FolderExclusions(Repository, patterns);
    }
}