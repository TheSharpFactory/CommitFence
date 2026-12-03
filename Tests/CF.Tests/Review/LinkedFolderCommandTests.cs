using System;
using System.IO;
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

    // the repository with the rule of the tests, by the folder git reports for it: a link into it is made to that spelling
    private static string TopOf(GitSandbox sandbox, string name)
    {
        var repository = sandbox.CreateRepository(name);

        repository.Write("commitfence.json", FixPlace.SettingsWith(FixPlace.BracesRule));

        return Path.GetFullPath(repository.Git("rev-parse", "--show-toplevel"));
    }
}