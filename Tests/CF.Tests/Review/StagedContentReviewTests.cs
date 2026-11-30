using System;
using System.Collections.Generic;
using System.IO;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The pre-commit hook on real git and the real program: what is staged is what is judged, also when the file on disk was
/// changed after it was staged.
/// </summary>
public sealed class StagedContentReviewTests
{
    private static string ExamplePath { get; } = "src/Example.cs";

    private static string NoteStart { get; } = "1 file was judged as git holds it, because the working folder holds another version";

    /// <summary>
    /// A breach is staged and the file on disk is fixed afterwards: the hook still blocks, at the line the breach has in the
    /// staged text, and it says the file was judged as git holds it.
    /// </summary>
    [Fact]
    public void ABreachStagedAndFixedOnDiskAfterwardsIsReportedAtTheStagedLine()
    {
        using(var sandbox = new GitSandbox())
        {
            var staged = ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignBad);
            var onDisk = ReviewSources.Class("Example", ReviewSources.SignOk);
            var repository = Prepare(sandbox, ReviewSources.Class("Example", ReviewSources.Add), staged);

            repository.Write(ExamplePath, onDisk);

            var review = sandbox.RunProgram(repository.Folder, "review", "--hook", "pre-commit");

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"{ExamplePath}({ReviewSources.LineOf(staged, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.Contains("TEAM010", review.Output, StringComparison.Ordinal);
            Assert.Contains(NoteStart, review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A file is staged clean and broken on disk afterwards: what is committed is clean, so nothing is reported and the commit
    /// passes.
    /// </summary>
    [Fact]
    public void AFileStagedCleanAndBrokenOnDiskAfterwardsPasses()
    {
        using(var sandbox = new GitSandbox())
        {
            var staged = ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignOk);
            var onDisk = ReviewSources.Class("Example", ReviewSources.Add, ReviewSources.SignBad);
            var repository = Prepare(sandbox, ReviewSources.Class("Example", ReviewSources.Add), staged);

            repository.Write(ExamplePath, onDisk);

            var review = sandbox.RunProgram(repository.Folder, "review", "--hook", "pre-commit");

            Assert.True(review.ExitCode == 0, $"Expected the review to pass, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.DoesNotContain("TEAM010", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A staged file with a syntax error whose copy on disk was changed afterwards is a file that does not parse, and the
    /// review is incomplete.
    /// </summary>
    [Fact]
    public void AStagedFileThatDoesNotParseIsIncompleteWhateverTheDiskHolds()
    {
        using(var sandbox = new GitSandbox())
        {
            var staged = ReviewSources.ClassWith("public class Example", "public int Sign(int x)\n{\n    return 0;");
            var onDisk = ReviewSources.Class("Example", ReviewSources.Add);
            var repository = Prepare(sandbox, ReviewSources.Class("Example", ReviewSources.Twice), staged);

            repository.Write(ExamplePath, onDisk);

            var review = sandbox.RunProgram(repository.Folder, "review", "--hook", "pre-commit");

            Assert.True(review.ExitCode == 2, $"Expected the review to be incomplete, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains("does not parse", review.Output, StringComparison.Ordinal);
            Assert.Contains(ExamplePath, review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A commit made with its own index (as a commit of named files is) stages a new file that the repository's index does
    /// not hold, and the file on disk is what was staged. That index is the one the files are compared with, so the file is
    /// judged by its path and no note is made.
    /// </summary>
    [Fact]
    public void TheIndexOfTheCommitBeingMadeIsTheOneTheFilesAreComparedWith()
    {
        using(var sandbox = new GitSandbox())
        {
            var committed = ReviewSources.Class("Example", ReviewSources.Add);
            var added = ReviewSources.Class("Added", ReviewSources.Add, ReviewSources.SignBad);
            var repository = Prepare(sandbox, committed, committed);
            var ownIndex = new Dictionary<string, string>(StringComparer.Ordinal) { ["GIT_INDEX_FILE"] = Path.Combine(sandbox.Root, "index-of-the-commit") };

            repository.Write("src/Added.cs", added);
            sandbox.RunGitWith(repository.Folder, ownIndex, "read-tree", "HEAD");
            sandbox.RunGitWith(repository.Folder, ownIndex, "add", "src/Added.cs");

            var review = sandbox.RunProgramWith(repository.Folder, ownIndex, "review", "--hook", "pre-commit");

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"src/Added.cs({ReviewSources.LineOf(added, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("as git holds", review.Output, StringComparison.Ordinal);
        }
    }

    private static SandboxRepository Prepare(GitSandbox sandbox, string committed, string staged)
    {
        var repository = sandbox.CreateRepository("staged-content");

        repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.Team010));
        repository.Write(ExamplePath, committed);
        repository.Commit("base");
        repository.Write(ExamplePath, staged);
        repository.Git("add", ExamplePath);

        return repository;
    }
}