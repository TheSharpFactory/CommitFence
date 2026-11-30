using System;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The review of staged files on real git and the real program, for a rule about the folder of a class inside its project.
/// </summary>
public sealed class FolderInProjectReviewTests
{
    private static string InJsonContexts { get; } = /*lang=json,strict*/ """
        {
            "id": "FP",
            "language": "csharp",
            "for": "class",
            "severity": "block",
            "title": "A class lives in the JsonContexts folder of its project",
            "require": { "folderInProject": "/JsonContexts" }
        }
        """;

    /// <summary>
    /// A class staged in a folder of its project that is not JsonContexts is reported, and one staged in the JsonContexts folder
    /// of its project is not, though both lie under the folder of another name the rule used to match.
    /// </summary>
    [Fact]
    public void AStagedClassIsJudgedByItsFolderInsideItsProject()
    {
        using(var sandbox = new GitSandbox())
        {
            var other = ReviewSources.Class("Ctx");
            var inside = ReviewSources.Class("Ctx2");
            var repository = sandbox.CreateRepository("folder-in-project");

            repository.Write("commitfence.json", ReviewSources.Settings(InJsonContexts));
            repository.Write("App/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
            repository.Commit("base");
            repository.Write("App/Other/Ctx.cs", other);
            repository.Write("App/JsonContexts/Ctx2.cs", inside);
            repository.Git("add", "App");

            var review = sandbox.RunProgram(repository.Folder, "review", "--hook", "pre-commit");

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"App/Other/Ctx.cs({ReviewSources.LineOf(other, "public class Ctx")},", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("App/JsonContexts/Ctx2.cs(", review.Output, StringComparison.Ordinal);
        }
    }
}