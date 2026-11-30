using System;
using CF.Core.Ports;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The reviews that make no build, on real git and the real program: each C# file is judged by the analysis library, from
/// the file alone, and only what touches the lines of the change is reported.
/// </summary>
public sealed class AnalysisReviewTests
{
    private static string BracedIfKnown { get; } = """
        public int Known(int x)
        {
            if(x > 0)
            {
                return 1;
            }

            return 0;
        }
        """;

    private static string TupleKnown { get; } = """
        public object Pair()
        {
            return System.Tuple.Create(1, 2);
        }
        """;

    private static string BracedIfAdded { get; } = """
        public int Added(int y)
        {
            if(y > 0)
            {
                return 1;
            }

            return 0;
        }
        """;

    private static string TupleAdded { get; } = """
        public object Triple()
        {
            return System.Tuple.Create(3, 4, 5);
        }
        """;

    private static string DirectivesInAString { get; } = """"
        public string Text()
        {
            return """
                #if DEBUG
                a line of text
                #endif
                """;
        }
        """";

    private static string NamedLikeItsFile { get; } = /*lang=json,strict*/ """
        {
            "id": "CR22-2",
            "language": "csharp",
            "for": "class",
            "severity": "block",
            "title": "A file is named after its type",
            "require": { "isNamedLikeFile": true }
        }
        """;

    private static string BracedIfInTests { get; } = /*lang=json,strict*/ """
        {
            "id": "TEAM010",
            "language": "csharp",
            "for": "if-statement",
            "severity": "block",
            "title": "No braces around a single-line if",
            "where": { "statementsInBody": 1, "bodyFitsOnOneLine": true },
            "require": { "braces": false },
            "paths": [ "tests/**" ]
        }
        """;

    /// <summary>
    /// A staged change that breaks a shape rule and a meaning rule on the lines it touches, and breaks both again on lines
    /// it does not touch: the findings are exactly the ones on the touched lines, under the path in the repository.
    /// </summary>
    /// <param name="form">Either <c>hook</c> or <c>staged</c>.</param>
    [Theory]
    [InlineData("hook")]
    [InlineData("staged")]
    public void OnlyTheBreachesOnTheTouchedLinesAreReportedUnderTheRepositoryPath(string form)
    {
        using(var sandbox = new GitSandbox())
        {
            var before = ReviewSources.Class("Pair", BracedIfKnown, TupleKnown);
            var after = ReviewSources.Class("Pair", BracedIfKnown, TupleKnown, BracedIfAdded, TupleAdded);
            var repository = Prepare(sandbox, ReviewSources.Settings(ReviewSources.Team010, ReviewSources.NoSystemTuple), new StagedExample { Before = before, After = after });

            var review = RunForm(sandbox, repository, form);

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"{ExamplePath}({ReviewSources.LineOf(after, "if(y > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.Contains($"{ExamplePath}({ReviewSources.LineOf(after, "Tuple.Create(3, 4, 5)")},", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain($"{ExamplePath}({ReviewSources.LineOf(after, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain($"{ExamplePath}({ReviewSources.LineOf(after, "Tuple.Create(1, 2)")},", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The review knows the name of the file it judges: a class declared on a touched line in a file named for another class
    /// is found by the rule that a file is named after its type.
    /// </summary>
    [Fact]
    public void AClassNotNamedLikeItsFileIsFound()
    {
        using(var sandbox = new GitSandbox())
        {
            var before = ReviewSources.Class("Order", ReviewSources.Add);
            var after = ReviewSources.Class("Invoice", ReviewSources.Add);
            var repository = Prepare(sandbox, ReviewSources.Settings(NamedLikeItsFile), new StagedExample { Before = before, After = after, Path = "src/Order.cs" });

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"src/Order.cs({ReviewSources.LineOf(after, "public class Invoice")},", review.Output, StringComparison.Ordinal);
            Assert.Contains("CR22-2", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("as git holds", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A rule whose paths do not hold the staged file finds nothing in it, while a rule with no paths still does.
    /// </summary>
    [Fact]
    public void ARuleWhosePathsLeaveTheFileOutFindsNothingInIt()
    {
        using(var sandbox = new GitSandbox())
        {
            var before = ReviewSources.Class("Pair", BracedIfKnown);
            var after = ReviewSources.Class("Pair", BracedIfKnown, BracedIfAdded, TupleAdded);
            var repository = Prepare(sandbox, ReviewSources.Settings(BracedIfInTests, ReviewSources.NoSystemTuple), new StagedExample { Before = before, After = after });

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains("CR17-3", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("TEAM010", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A staged file with a syntax error leaves the review incomplete for that file: it is never reported as clean.
    /// </summary>
    [Fact]
    public void AFileThatDoesNotParseMakesTheReviewIncomplete()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.Settings(ReviewSources.Team010), new StagedExample { After = "public class Broken {" });

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 2, $"Expected the review to be incomplete, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains("does not parse", review.Output, StringComparison.Ordinal);
            Assert.Contains(ExamplePath, review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A review of named files without <c>--quick</c> judges a rule about what the code means, and says nothing of it as a
    /// rule that was not run for lack of a build.
    /// </summary>
    [Fact]
    public void NamedFilesAreJudgedForMeaningAndNothingIsSaidToBeNotRun()
    {
        using(var sandbox = new GitSandbox())
        {
            var source = ReviewSources.Class("Pair", TupleKnown);
            var repository = Prepare(sandbox, ReviewSources.Settings(ReviewSources.NoSystemTuple), new StagedExample { After = source });

            var review = sandbox.RunProgram(repository.Folder, "review", "--files", ExamplePath);

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"{ExamplePath}({ReviewSources.LineOf(source, "Tuple.Create(1, 2)")},", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("not run", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("does not build", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A staged file whose only <c>#if</c> is a line inside a raw string literal is reviewed whole: it is not read in part and
    /// the review is not incomplete.
    /// </summary>
    [Fact]
    public void ADirectiveInsideAStringDoesNotMakeTheReviewIncomplete()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.Settings(ReviewSources.Team010), new StagedExample { After = ReviewSources.Class("Quoted", DirectivesInAString) });

            var review = RunForm(sandbox, repository, "staged");

            Assert.True(review.ExitCode == 0, $"Expected the review to pass, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.DoesNotContain("read in part", review.Output, StringComparison.Ordinal);
        }
    }

    private static string ExamplePath { get; } = "src/Example.cs";

    private static SandboxRepository Prepare(GitSandbox sandbox, string settings, StagedExample example)
    {
        var repository = sandbox.CreateRepository("analysis");
        var file = example.Path == null ? ExamplePath : example.Path;

        repository.Write("commitfence.json", settings);
        if(example.Before != null)
            repository.Write(file, example.Before);

        repository.Commit("base");
        repository.Write(file, example.After);
        repository.Git("add", file);

        return repository;
    }

    private static ProcessResult RunForm(GitSandbox sandbox, SandboxRepository repository, string form)
    {
        if(string.CompareOrdinal(form, "hook") == 0)
            return sandbox.RunProgram(repository.Folder, "review", "--hook", "pre-commit");

        return sandbox.RunProgram(repository.Folder, "review", "--staged", "--quick");
    }
}