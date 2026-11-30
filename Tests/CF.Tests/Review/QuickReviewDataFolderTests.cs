using System;
using System.IO;
using CF.Core.Ports;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A review without a build on real git and the real program: what it leaves in the program's data folder and in the
/// repository's own git folder. These start git and the program, and no build.
/// </summary>
public sealed class QuickReviewDataFolderTests
{
    private static string IndexCopyPrefix { get; } = "commitfence-index-";

    /// <summary>
    /// A review without a build of staged files makes no folder for the repository in the data folder, and the hook form
    /// makes nothing at all there. Neither leaves a copy of the index in the repository's git folder.
    /// </summary>
    /// <param name="form">Either <c>hook</c> (<c>review --hook pre-commit</c>) or <c>staged</c> (<c>review --staged --quick</c>).</param>
    [Theory]
    [InlineData("hook")]
    [InlineData("staged")]
    public void ARealQuickReviewLeavesNoRepositoryFolderInTheDataFolder(string form)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("quick");

            repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.Team010));
            repository.Write("Example.cs", ReviewSources.Class("Example", ReviewSources.SignBad));
            repository.Git("add", "commitfence.json", "Example.cs");

            Assert.False(Directory.Exists(sandbox.DataFolder));

            var review = RunForm(sandbox, repository, form);

            Assert.True(review.ExitCode == 1, $"Expected the review to block with a finding, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains("TEAM010", review.Output, StringComparison.Ordinal);
            if(Directory.Exists(sandbox.DataFolder))
                Assert.Empty(Directory.GetDirectories(sandbox.DataFolder));

            if(string.CompareOrdinal(form, "hook") == 0 && Directory.Exists(sandbox.DataFolder))
                Assert.Empty(Directory.GetFileSystemEntries(sandbox.DataFolder));

            foreach(var path in Directory.EnumerateFiles(Path.Combine(repository.Folder, ".git"), "*", SearchOption.AllDirectories))
            {
                Assert.False(Path.GetFileName(path).StartsWith(IndexCopyPrefix, StringComparison.Ordinal), "A copy of the index was left at " + path);
            }
        }
    }

    private static ProcessResult RunForm(GitSandbox sandbox, SandboxRepository repository, string form)
    {
        if(string.CompareOrdinal(form, "hook") == 0)
            return sandbox.RunProgram(repository.Folder, "review", "--hook", "pre-commit");

        return sandbox.RunProgram(repository.Folder, "review", "--staged", "--quick");
    }
}