using System;
using System.IO;
using CF.Core.Ports;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The commands that name one file, fix, rules try and review of named files, on real git and the real program, for a file
/// behind a link and from a current folder reached through a link. Every link of a test leads to a folder of its sandbox and
/// is removed when the test ends; a link that must end inside the repository is made to the folder git reports for it.
/// </summary>
public sealed class LinkedFolderCommandTests
{
    private static string Source { get; } = "class A\n{\n    void M(int x)\n    {\n        if(x > 0) return;\n    }\n}\n";

    private static string LinkRefused { get; } = "this machine does not let a program make a link to a folder";

    /// <summary>
    /// fix --apply of a file behind a link that leads outside the repository is refused with its sentence, and the file outside
    /// keeps its bytes.
    /// </summary>
    [Fact]
    public void FixApplyThroughALinkThatLeadsOutsideIsRefusedAndWritesNothing()
    {
        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "fix-outside");
            var outside = Path.Combine(sandbox.Root, "outside");
            var outsideFile = Path.Combine(outside, "Sample.cs");
            var link = Path.Combine(top, "jout");

            Directory.CreateDirectory(outside);
            File.WriteAllText(outsideFile, Source);

            var before = File.ReadAllBytes(outsideFile);

            try
            {
                if(!TestLink.TryFolderLink(link, outside))
                    Assert.Skip(LinkRefused);

                var fix = sandbox.RunProgram(top, "fix", "T-BRACES", "jout/Sample.cs", "--apply");

                Assert.True(fix.ExitCode == 1, $"fix ended with {fix.ExitCode}: {fix.Output}{fix.Error}");
                Assert.Equal("No automatic fix: the file lies behind the link jout, which leads outside the working folder of the repository.", fix.Error.TrimEnd());
                Assert.Equal(string.Empty, fix.Output);
                Assert.Equal(before, File.ReadAllBytes(outsideFile));
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// fix --apply of a file behind a link that ends inside the repository changes the real file and names it by its real path.
    /// </summary>
    [Fact]
    public void FixApplyThroughALinkThatEndsInsideChangesTheRealFileAndNamesIt()
    {
        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "fix-inside");
            var real = Path.Combine(top, "lib", "Sample.cs");
            var link = Path.Combine(top, "jin");

            Directory.CreateDirectory(Path.GetDirectoryName(real));
            File.WriteAllText(real, Source);

            try
            {
                if(!TestLink.TryFolderLink(link, Path.Combine(top, "lib")))
                    Assert.Skip(LinkRefused);

                var fix = sandbox.RunProgram(top, "fix", "T-BRACES", "jin/Sample.cs", "--apply");

                Assert.True(fix.ExitCode == 0, $"fix ended with {fix.ExitCode}: {fix.Output}{fix.Error}");
                Assert.Equal("Applied the fix to lib/Sample.cs.", fix.Output.TrimEnd());
                Assert.Contains("        if(x > 0)\n        {\n            return;\n        }\n", File.ReadAllText(real), StringComparison.Ordinal);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// fix from a current folder reached through a link to the repository prepares the patch of the file, named by the path
    /// git knows, and changes nothing.
    /// </summary>
    [Fact]
    public void FixFromAFolderReachedThroughALinkPreparesThePatch()
    {
        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "fix-via");
            var file = Path.Combine(top, "src", "Sample.cs");
            var via = Path.Combine(sandbox.Root, "via");

            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, Source);

            try
            {
                if(!TestLink.TryFolderLink(via, top))
                    Assert.Skip(LinkRefused);

                var fix = sandbox.RunProgram(via, "fix", "T-BRACES", "src/Sample.cs");

                Assert.True(fix.ExitCode == 0, $"fix ended with {fix.ExitCode}: {fix.Output}{fix.Error}");
                Assert.StartsWith("diff --git a/src/Sample.cs b/src/Sample.cs\n--- a/src/Sample.cs\n+++ b/src/Sample.cs\n", fix.Output, StringComparison.Ordinal);
                Assert.Contains("-        if(x > 0) return;", fix.Output, StringComparison.Ordinal);
                Assert.Equal(Source, File.ReadAllText(file));
            }
            finally
            {
                TestLink.Remove(via);
            }
        }
    }

    /// <summary>
    /// rules try of a file behind a link that leads outside the folder of the settings file says so, with the exit code of a
    /// file it cannot read, and judges nothing.
    /// </summary>
    [Fact]
    public void RulesTryThroughALinkThatLeadsOutsideJudgesNothing()
    {
        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "try-outside");
            var outside = Path.Combine(sandbox.Root, "outside");
            var link = Path.Combine(top, "jout");

            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(outside, "Sample.cs"), Source);

            try
            {
                if(!TestLink.TryFolderLink(link, outside))
                    Assert.Skip(LinkRefused);

                var trial = sandbox.RunProgram(top, "rules", "try", "T-BRACES", "jout/Sample.cs");

                Assert.True(trial.ExitCode == 3, $"rules try ended with {trial.ExitCode}: {trial.Output}{trial.Error}");
                Assert.Equal("The file 'jout/Sample.cs' is not read: it lies behind the link jout, which leads outside the folder of the settings file.", trial.Error.TrimEnd());
                Assert.Equal(string.Empty, trial.Output);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// From a current folder reached through a link to the repository, review --files with the repository's settings file and
    /// rules try both name the file by the path git knows.
    /// </summary>
    [Fact]
    public void ReviewAndRulesTryFromAFolderReachedThroughALinkNameThePathGitKnows()
    {
        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "review-via");
            var via = Path.Combine(sandbox.Root, "via");

            Directory.CreateDirectory(Path.Combine(top, "src"));
            File.WriteAllText(Path.Combine(top, "src", "Sample.cs"), Source);

            try
            {
                if(!TestLink.TryFolderLink(via, top))
                    Assert.Skip(LinkRefused);

                var review = sandbox.RunProgram(via, "review", "--files", "src/Sample.cs", "--settings", Path.Combine(top, "commitfence.json"));
                var trial = sandbox.RunProgram(via, "rules", "try", "T-BRACES", "src/Sample.cs");

                Assert.True(review.ExitCode == 1, $"review ended with {review.ExitCode}: {review.Output}{review.Error}");
                Assert.Contains("src/Sample.cs(5,9)", review.Output, StringComparison.Ordinal);
                Assert.DoesNotContain("../", review.Output, StringComparison.Ordinal);
                Assert.True(trial.ExitCode == 0, $"rules try ended with {trial.ExitCode}: {trial.Output}{trial.Error}");
                Assert.StartsWith("src/Sample.cs(5,9): breaks it", trial.Output, StringComparison.Ordinal);
            }
            finally
            {
                TestLink.Remove(via);
            }
        }
    }

    /// <summary>
    /// From a folder below the top of a repository reached through a link, review --files leaves out a file of an excluded
    /// folder beside the current one, whether the settings lie at the top of the repository or in a folder of it.
    /// </summary>
    /// <param name="settings">The path of the settings file in the repository.</param>
    [Theory]
    [InlineData("commitfence.json")]
    [InlineData(".config/commitfence.json")]
    public void ReviewFromASubfolderReachedThroughALinkLeavesOutTheExcludedFolderBesideIt(string settings)
    {
        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "exclude-via");
            var via = Path.Combine(sandbox.Root, "via");
            var settingsPath = Path.Combine(top, settings);
            var files = new string[] { "src/App/Sample.cs", "src/Generated/Sample.cs" };

            foreach(var file in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(top, file)));
                File.WriteAllText(Path.Combine(top, file), Source);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
            File.WriteAllText(settingsPath, "{\"excludeFolders\":[\"src/Generated\"],\"rules\":[" + FixPlace.BracesRule + "]}");

            try
            {
                if(!TestLink.TryFolderLink(via, top))
                    Assert.Skip(LinkRefused);

                var review = sandbox.RunProgram(Path.Combine(via, "src", "App"), "review", "--files", "Sample.cs", "../Generated/Sample.cs", "--settings", "../../" + settings);

                Assert.True(review.ExitCode == 1, $"review ended with {review.ExitCode}: {review.Output}{review.Error}");
                Assert.Contains("src/App/Sample.cs(5,9)", review.Output, StringComparison.Ordinal);
                Assert.Contains("1 of 1 files reviewed: 1 blocking, 0 warning.", review.Output, StringComparison.Ordinal);
                Assert.Contains("1 file excluded by folder settings.", review.Output, StringComparison.Ordinal);
                Assert.DoesNotContain("src/Generated/", review.Output, StringComparison.Ordinal);
            }
            finally
            {
                TestLink.Remove(via);
            }
        }
    }

    /// <summary>
    /// From an excluded folder that is itself a link to a folder beside it, review --files leaves out the file by the path it
    /// was named by, though git names the current folder by the link's target; from the target, the same file is judged.
    /// </summary>
    [Fact]
    public void ReviewFromAnExcludedFolderThatIsALinkInsideTheRepositoryLeavesOutItsFile()
    {
        // elsewhere the system gives a program the target as its current folder: it cannot tell it was started from the link
        Assert.SkipUnless(OperatingSystem.IsWindows(), "only on Windows does a program see the link in its current folder");

        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "exclude-inner");
            var shared = Path.Combine(top, "src", "Shared");
            var generated = Path.Combine(top, "src", "Generated");

            Directory.CreateDirectory(shared);
            File.WriteAllText(Path.Combine(shared, "Sample.cs"), Source);
            File.WriteAllText(Path.Combine(top, "commitfence.json"), "{\"excludeFolders\":[\"src/Generated\"],\"rules\":[" + FixPlace.BracesRule + "]}");

            try
            {
                if(!TestLink.TryFolderLink(generated, shared))
                    Assert.Skip(LinkRefused);

                Assert.Equal("src/Shared/", sandbox.Git(generated, "rev-parse", "--show-prefix"));

                var excluded = sandbox.RunProgram(generated, "review", "--files", "Sample.cs", "--settings", "../../commitfence.json");
                var direct = sandbox.RunProgram(shared, "review", "--files", "Sample.cs", "--settings", "../../commitfence.json");

                Assert.True(excluded.ExitCode == 0, $"review ended with {excluded.ExitCode}: {excluded.Output}{excluded.Error}");
                Assert.Contains("1 file excluded by folder settings.", excluded.Output, StringComparison.Ordinal);
                Assert.DoesNotContain("Sample.cs", excluded.Output, StringComparison.Ordinal);
                Assert.True(direct.ExitCode == 1, $"review ended with {direct.ExitCode}: {direct.Output}{direct.Error}");
                Assert.Contains("src/Shared/Sample.cs(5,9)", direct.Output, StringComparison.Ordinal);
                Assert.DoesNotContain("excluded", direct.Output, StringComparison.Ordinal);
            }
            finally
            {
                TestLink.Remove(generated);
            }
        }
    }

    /// <summary>
    /// rules try of a file behind a link that ends inside the folder of the settings file names the file it judged: the real one.
    /// </summary>
    [Fact]
    public void RulesTryThroughALinkThatEndsInsideNamesTheRealFile()
    {
        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "try-inside");
            var link = Path.Combine(top, "jin");

            Directory.CreateDirectory(Path.Combine(top, "lib"));
            File.WriteAllText(Path.Combine(top, "lib", "Sample.cs"), Source);

            try
            {
                if(!TestLink.TryFolderLink(link, Path.Combine(top, "lib")))
                    Assert.Skip(LinkRefused);

                var trial = sandbox.RunProgram(top, "rules", "try", "T-BRACES", "jin/Sample.cs");

                Assert.True(trial.ExitCode == 0, $"rules try ended with {trial.ExitCode}: {trial.Output}{trial.Error}");
                Assert.StartsWith("lib/Sample.cs(5,9): breaks it", trial.Output, StringComparison.Ordinal);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// A link whose target folder was removed: rules try of a file behind it says so, with the exit code of a file it cannot
    /// read, and a whole review of the link names it as the link, not as lying behind itself.
    /// </summary>
    [Fact]
    public void ALinkWhoseTargetWasRemovedIsSaidAndNothingBehindItIsJudged()
    {
        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "dead");
            var target = Path.Combine(top, "gen");
            var link = Path.Combine(top, "jdead");

            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "Sample.cs"), Source);

            try
            {
                if(!TestLink.TryFolderLink(link, target))
                    Assert.Skip(LinkRefused);

                Directory.Delete(target, true);

                var trial = sandbox.RunProgram(top, "rules", "try", "T-BRACES", "jdead/Sample.cs");
                var review = sandbox.RunProgram(top, "review", "--all", "jdead");

                Assert.True(trial.ExitCode == 3, $"rules try ended with {trial.ExitCode}: {trial.Output}{trial.Error}");
                Assert.Equal("The file 'jdead/Sample.cs' is not read: it lies behind the link jdead, and where that link leads cannot be read.", trial.Error.TrimEnd());
                Assert.Equal(string.Empty, trial.Output);
                Assert.True(review.ExitCode == 3, $"review ended with {review.ExitCode}: {review.Output}{review.Error}");
                Assert.Contains("'jdead' is a link, and where it leads cannot be read", review.Output + review.Error, StringComparison.Ordinal);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// review --files with a settings file whose folder is reached through a link: a link to obj, at that folder or above it,
    /// leaves out the file, and a link to an ordinary folder does not.
    /// </summary>
    /// <param name="target">The folder of the repository the link leads to.</param>
    /// <param name="folder">The folder of the settings file and the source, below the link.</param>
    /// <param name="exitCode">The exit code of the review.</param>
    [Theory]
    [InlineData("obj", "", 0)]
    [InlineData("obj", "deep/", 0)]
    [InlineData("lib", "", 1)]
    public void ReviewWithSettingsReachedThroughALinkLeavesOutOnlyABuiltInFolder(string target, string folder, int exitCode)
    {
        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "settings-link");
            var real = Path.Combine(top, target, folder);
            var link = Path.Combine(top, "view");

            Directory.CreateDirectory(real);
            File.WriteAllText(Path.Combine(real, "Sample.cs"), Source);
            File.Copy(Path.Combine(top, "commitfence.json"), Path.Combine(real, "commitfence.json"));

            try
            {
                if(!TestLink.TryFolderLink(link, Path.Combine(top, target)))
                    Assert.Skip(LinkRefused);

                var review = sandbox.RunProgram(top, "review", "--files", "view/" + folder + "Sample.cs", "--settings", "view/" + folder + "commitfence.json");

                Assert.True(review.ExitCode == exitCode, $"review ended with {review.ExitCode}: {review.Output}{review.Error}");
                Assert.Equal(exitCode == 0, review.Output.Contains("1 file excluded by folder settings.", StringComparison.Ordinal));
                Assert.Equal(exitCode == 1, review.Output.Contains("Sample.cs(5,9)", StringComparison.Ordinal));
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// review --all of a target below bin that is a link to a tracked folder judges nothing and says why, named as a folder, as
    /// a project file or, where a program sees the link in its current folder, from inside it. The tracked folder itself, and a
    /// link to it beside bin, are judged.
    /// </summary>
    [Fact]
    public void AWholeReviewOfALinkBelowABuiltInFolderDoesNotFollowItOut()
    {
        using(var sandbox = new GitSandbox())
        {
            var top = TopOf(sandbox, "all-below-bin");
            var source = Path.Combine(top, "src");
            var below = Path.Combine(top, "bin", "view");
            var beside = Path.Combine(top, "view");

            Directory.CreateDirectory(source);
            Directory.CreateDirectory(Path.GetDirectoryName(below));
            File.WriteAllText(Path.Combine(source, "Sample.cs"), Source);
            File.WriteAllText(Path.Combine(source, "App.csproj"), ReviewSources.ProjectFile);
            sandbox.Git(top, "add", ".");
            sandbox.Git(top, "commit", "-q", "-m", "first");

            try
            {
                if(!TestLink.TryFolderLink(below, source) || !TestLink.TryFolderLink(beside, source))
                    Assert.Skip(LinkRefused);

                AssertTargetLeftOut(sandbox.RunProgram(top, "review", "--all", "bin/view"));
                AssertTargetLeftOut(sandbox.RunProgram(top, "review", "--all", "bin/view/App.csproj"));

                if(OperatingSystem.IsWindows())
                    AssertTargetLeftOut(sandbox.RunProgram(below, "review", "--all", "."));

                foreach(var target in new string[] { "src", "view" })
                {
                    var judged = sandbox.RunProgram(top, "review", "--all", target);

                    Assert.True(judged.ExitCode == 1, $"review ended with {judged.ExitCode}: {judged.Output}{judged.Error}");
                    Assert.Contains("src/Sample.cs(5,9)", judged.Output, StringComparison.Ordinal);
                    Assert.DoesNotContain("excluded", judged.Output, StringComparison.Ordinal);
                }
            }
            finally
            {
                TestLink.Remove(below);
                TestLink.Remove(beside);
            }
        }
    }

    private static void AssertTargetLeftOut(ProcessResult review)
    {
        Assert.True(review.ExitCode == 0, $"review ended with {review.ExitCode}: {review.Output}{review.Error}");
        Assert.Contains("2 files excluded: the target was named by a path in a .git, bin or obj folder.", review.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Sample.cs", review.Output, StringComparison.Ordinal);
    }

    // the repository with the rule of the tests, by the folder git reports for it: a link into it is made to that spelling
    private static string TopOf(GitSandbox sandbox, string name)
    {
        var repository = sandbox.CreateRepository(name);

        repository.Write("commitfence.json", FixPlace.SettingsWith(FixPlace.BracesRule));

        return Path.GetFullPath(repository.Git("rev-parse", "--show-toplevel"));
    }
}