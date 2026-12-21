using System;
using System.Linq;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>Checks layout rules against real committed Git changes.</summary>
public sealed class LayoutReviewTests
{
    private static string EarlyExitRule { get; } = /*lang=json*/ """
        {
            "id": "LAYOUT",
            "language": "csharp",
            "for": "statement",
            "severity": "block",
            "title": "Leave a blank line after an early exit",
            "where": { "follows": "early-exit" },
            "require": { "blankLineBefore": true }
        }
        """;

    private static string LineEndingsRule { get; } = /*lang=json*/ """
        {
            "id": "LF",
            "language": "csharp",
            "for": "file",
            "severity": "block",
            "title": "Use LF line endings",
            "require": { "lineEndings": ["lf", "none"] }
        }
        """;

    private static string Source { get; } = """
        public static class Sample
        {
            public static void Run(string x)
            {
                Run(x.Trim());
            }
        }
        """ + "\n";

    private static string SourcePath { get; } = "Sample.cs";

    /// <summary>Checks that a push reviews an unchanged statement when its preceding layout changed.</summary>
    /// <param name="previous">The text before the unchanged statement at the base commit.</param>
    [Theory]
    [InlineData("        if(x == null)\n            return;\n\n")]
    [InlineData("")]
    public void PushReviewsTheStatementAfterTheChangedGap(string previous)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("statement-reach");
            var before = WithPredecessor(previous);
            var after = WithPredecessor("        if(x == null)\n            return;\n");
            var actionLine = ReviewSources.LineOf(after, "Run(x.Trim());");

            WriteProject(repository, EarlyExitRule);
            repository.Write(SourcePath, before);
            var baseCommit = repository.Commit("initial");

            repository.Write(SourcePath, after);
            var headCommit = repository.Commit("changed the gap");

            var review = sandbox.RunProgram(repository.Folder, "review", "--base", baseCommit, "--head", headCommit);

            Assert.Equal(1, review.ExitCode);
            Assert.Contains($"Sample.cs({actionLine},9): error LAYOUT:", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("incomplete", review.Output, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Checks that a review reads an LF blob as committed under a local autofix setting.</summary>
    [Fact]
    public void ReadsCommittedLfEvenWithLocalAutocrlfEnabled()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("line-endings");
            var crlf = Source.Replace("class Sample", "class WithCrLf", StringComparison.Ordinal)
                .Replace("\n", "\r\n", StringComparison.Ordinal);

            WriteProject(repository, LineEndingsRule);
            repository.Write(SourcePath, Source);
            repository.Write("WithCrLf.cs", crlf);
            repository.Commit("committed LF and CRLF files");
            repository.Git("config", "--local", "core.autocrlf", "true");

            var review = sandbox.RunProgram(repository.Folder, "review", "--all");

            Assert.Equal(1, review.ExitCode);
            Assert.Contains("WithCrLf.cs(1,1): error LF:", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("Sample.cs(", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("incomplete", review.Output, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Checks that a review of all files with a syntax-only brace rule reports exactly the braced single-line if, at its
    /// line and column, with the matching exit code and no incomplete notice.
    /// </summary>
    /// <param name="statement">A braced or unbraced if before the final return.</param>
    /// <param name="expectedExit">The exit code: 1 for the braced if that the rule forbids, 0 for the unbraced one.</param>
    [Theory]
    [InlineData("if(x > 0)\n        {\n            return 1;\n        }", 1)]
    [InlineData("if(x > 0)\n            return 1;", 0)]
    public void ReviewAllReportsTheBracedIfExactlyAndCompletely(string statement, int expectedExit)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("brace-rule");
            var source = $"public class Sample\n{{\n    public int Sign(int x)\n    {{\n        {statement}\n        return 0;\n    }}\n}}\n";
            var expectedFinding = $"Sample.cs({ReviewSources.LineOf(source, "if(x > 0)")},9): error TEAM010:";

            WriteProject(repository, ReviewSources.Team010);
            repository.Write(SourcePath, source);
            repository.Commit("sample");

            var review = sandbox.RunProgram(repository.Folder, "review", "--all");

            Assert.Equal(expectedExit, review.ExitCode);
            Assert.DoesNotContain("incomplete", review.Output, StringComparison.OrdinalIgnoreCase);
            var findings = 0;

            foreach(var line in review.Output.AsSpan().EnumerateLines())
            {
                if(!line.Contains(": error ", StringComparison.Ordinal) && !line.Contains(": warning ", StringComparison.Ordinal))
                    continue;

                Assert.True(line.StartsWith(expectedFinding, StringComparison.Ordinal), line.ToString());
                findings++;
            }

            Assert.Equal(expectedExit, findings);
        }
    }

    private static string WithPredecessor(string previous)
    {
        return Source.Replace("        Run(x.Trim());", previous + "        Run(x.Trim());", StringComparison.Ordinal);
    }

    private static void WriteProject(SandboxRepository repository, string rule)
    {
        repository.Write("Demo.csproj", ReviewSources.ProjectFile + "\n");
        repository.Write("commitfence.json", ReviewSources.Settings(rule));
    }
}