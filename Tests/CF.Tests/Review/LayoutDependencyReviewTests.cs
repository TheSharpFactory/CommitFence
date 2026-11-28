using System;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>Checks that edits to a layout dependency bring an unchanged statement into a range review.</summary>
public sealed class LayoutDependencyReviewTests
{
    /// <summary>Checks that only changing the predecessor body can activate an early-exit rule.</summary>
    [Fact]
    public void ReviewsAfterChangingAnIfBodyToAnEarlyExit()
    {
        var before = Method("        if(stop)\n        {\n            Work();\n        }\n");
        var after = before.Replace("            Work();\n", "            return;\n", StringComparison.Ordinal);

        CheckDependency("follows", "early-exit", before, after);
    }

    /// <summary>Checks that deleting the first statement can make later declarations the opening group.</summary>
    [Fact]
    public void ReviewsAfterDeletingTheStatementAboveOpeningDeclarations()
    {
        var before = Method("        Setup();\n        var a = 1;\n        var b = 2;\n");
        var after = before.Replace("        Setup();\n", "", StringComparison.Ordinal);

        CheckDependency("follows", "opening-declaration", before, after);
    }

    /// <summary>Checks that edits above the first assertion can activate the spacing rule.</summary>
    /// <param name="changeAttribute">Whether to add a test attribute instead of deleting an earlier assertion.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReviewsTheFirstAssertWhenAnEarlierLineChanges(bool changeAttribute)
    {
        var before = Method("        Setup();\n        StepOne();\n        StepTwo();\n", "Assert.Empty(b);");
        var after = before.Replace("    void Run", "    [Fact]\n    void Run", StringComparison.Ordinal);

        if(!changeAttribute)
            before = after.Replace("        StepOne();", "        Assert.Empty(a);\n        StepOne();", StringComparison.Ordinal);

        CheckDependency("firstAssert", "true", before, after);
    }

    private static string Method(string prefix, string action = "Next();")
    {
        return "class Sample\n{\n    void Run(bool stop)\n    {\n" + prefix + "        " + action + "\n    }\n}\n";
    }

    private static void CheckDependency(string property, string value, string before, string after)
    {
        var match = string.CompareOrdinal(property, "firstAssert") == 0 ? value : $"\"{value}\"";
        var rule = $$"""
            {
                "id": "LAYOUT",
                "language": "csharp",
                "for": "statement",
                "severity": "block",
                "title": "Leave a blank line",
                "where": { "{{property}}": {{match}} },
                "require": { "blankLineBefore": true }
            }
            """;
        var action = string.CompareOrdinal(property, "firstAssert") == 0 ? "Assert.Empty(b);" : "Next();";

        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("layout-dependency");

            repository.Write("Demo.csproj", ReviewSources.ProjectFile + "\n");
            repository.Write("commitfence.json", ReviewSources.Settings(rule));
            repository.Write("Sample.cs", before);
            var baseCommit = repository.Commit("before dependency edit");

            repository.Write("Sample.cs", after);
            var headCommit = repository.Commit("edit only the dependency");
            var review = sandbox.RunProgram(repository.Folder, "review", "--base", baseCommit, "--head", headCommit);

            Assert.Equal(1, review.ExitCode);
            Assert.Contains($"Sample.cs({ReviewSources.LineOf(after, action)},9): error LAYOUT:", review.Output, StringComparison.Ordinal);
        }
    }
}