using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
using CF.Adapters.Storage;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>Checks that upgrades refresh tracked files in the private copy.</summary>
public sealed class LayoutCheckoutUpgradeTests
{
    /// <summary>
    /// Reviews the same tree, as a range review that builds, after a legacy checkout converted its LF files to CRLF: a review
    /// of a whole folder makes no private copy, so a range review is the one that keeps it.
    /// </summary>
    /// <param name="hasOldMarker">Whether the private copy records its old settings.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SameTreeReviewRefreshesLegacyLineEndings(bool hasOldMarker)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("legacy-checkout");
            var data = new FolderOfTest(sandbox.DataFolder);
            var location = new GitCommandLine(sandbox.Runner).FindRepository(repository.Folder);
            var folder = RepositoryDataFolder.For(data.RootFolder, location);
            var copy = Path.Combine(folder, "tree");
            var sourcePath = Path.Combine(copy, "Sample.cs");
            var buildOutput = Path.Combine(copy, "obj", "kept.txt");
            var index = Path.Combine(folder, "index");
            var environment = new Dictionary<string, string>(System.StringComparer.Ordinal)
            {
                ["GIT_INDEX_FILE"] = index,
                ["GIT_WORK_TREE"] = copy
            };
            var source = "public class Sample { }\n";

            repository.Write("README.txt", "readme\n");
            var baseCommit = repository.Commit("base");

            repository.Write("Demo.csproj", ReviewSources.ProjectFile + "\n");
            repository.Write("Sample.cs", source);
            repository.Write("commitfence.json", ReviewSources.Settings(/*lang=json*/ """
                {
                    "id": "LF",
                    "language": "csharp",
                    "for": "file",
                    "severity": "block",
                    "title": "Use LF line endings",
                    "require": { "lineEndings": "lf" }
                }
                """));
            repository.Commit("commit LF");
            var tree = repository.Git("rev-parse", "HEAD^{tree}");

            Directory.CreateDirectory(Path.Combine(copy, "obj"));
            File.WriteAllText(buildOutput, "keep");
            if(hasOldMarker)
                File.WriteAllText(Path.Combine(folder, "checkout-settings"), "core.autocrlf=true");

            repository.Git("config", "--local", "core.autocrlf", "true");
            var checkout = sandbox.RunGitWith(repository.Folder, environment, "read-tree", "-u", "--reset", tree);

            Assert.Equal(0, checkout.ExitCode);
            Assert.Equal("public class Sample { }\r\n", File.ReadAllText(sourcePath));

            // Give the index a later time so Git trusts the checkout's cached file stats.
            File.SetLastWriteTimeUtc(index, File.GetLastWriteTimeUtc(sourcePath).AddSeconds(5));
            var changes = sandbox.RunGitWith(repository.Folder, environment, "-c", "core.autocrlf=false", "diff-files", "--name-only");

            Assert.Equal(0, changes.ExitCode);
            Assert.Empty(changes.Output);

            var review = sandbox.RunProgram(repository.Folder, "review", "--base", baseCommit, "--head", "HEAD");

            Assert.Equal(source, File.ReadAllText(sourcePath));
            Assert.Equal("keep", File.ReadAllText(buildOutput));
            Assert.Equal(0, review.ExitCode);
        }
    }
}