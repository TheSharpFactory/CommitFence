using System;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A review of a whole folder on real git and the real program: the C# code is judged by the analysis library from the
/// working folder, and a file that does not parse leaves the review incomplete for that file only.
/// </summary>
public sealed class WholeFolderAnalysisTests
{
    /// <summary>
    /// A file that does not parse beside a file with a breach: the first is reported as not read, the second is judged, and
    /// the review says the files were judged one at a time.
    /// </summary>
    [Fact]
    public void AFileThatDoesNotParseDoesNotStopTheJudgingOfTheOthers()
    {
        var breach = ReviewSources.Class("Core", ReviewSources.Add, ReviewSources.SignBad);

        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("whole-parse");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", breach), new FileText("src/Broken.cs", "public class Broken {"));
            repository.Commit("a breach and a file that does not parse");

            var review = sandbox.RunProgram(repository.Folder, "review", "--all");

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"src/Core.cs({ReviewSources.LineOf(breach, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.Contains("src/Broken.cs", review.Output, StringComparison.Ordinal);
            Assert.Contains("does not parse", review.Output, StringComparison.Ordinal);
            Assert.Contains("judged one at a time", review.Output, StringComparison.Ordinal);
            Assert.Contains("incomplete", review.Output, StringComparison.Ordinal);
        }
    }
}