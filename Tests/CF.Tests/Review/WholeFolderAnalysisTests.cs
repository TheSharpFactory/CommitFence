using System;
using System.IO;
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

    /// <summary>
    /// A switch in one file over an enum that another file declares is judged with the enum, so the rule about what a switch
    /// is on reports nothing; the same switch over a string is reported once, at its line.
    /// </summary>
    [Fact]
    public void ASwitchOverAnEnumOfAnotherFileIsJudgedWithTheEnum()
    {
        var enumFile = "namespace Demo;\n\npublic enum Mode\n{\n    Fast,\n    Slow\n}\n";
        var overEnum = ReviewSources.Class("Router", RouteOver("Mode mode", "Mode.Fast"));
        var overString = ReviewSources.Class("Router", RouteOver("string mode", "\"fast\""));

        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("whole-switch");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.SwitchOnEnumsAndIntegers), new FileText("src/Mode.cs", enumFile), new FileText("src/Router.cs", overEnum));
            repository.Commit("a switch over an enum of another file");

            var resolved = sandbox.RunProgram(repository.Folder, "review", "--all");

            Assert.True(resolved.ExitCode == 0, $"Expected the review to pass, but it exited with {resolved.ExitCode}:{Environment.NewLine}{resolved.Output}{resolved.Error}");
            Assert.Equal(0, RuleHits.Count(resolved.Output, "CR16-2"));

            repository.Write("src/Router.cs", overString);
            repository.Commit("a switch over a string");

            var reported = sandbox.RunProgram(repository.Folder, "review", "--all");

            Assert.True(reported.ExitCode == 1, $"Expected the review to block, but it exited with {reported.ExitCode}:{Environment.NewLine}{reported.Output}{reported.Error}");
            Assert.Contains($"src/Router.cs({ReviewSources.LineOf(overString, "switch(mode)")},", reported.Output, StringComparison.Ordinal);
            Assert.Equal(1, RuleHits.Count(reported.Output, "CR16-2"));
        }
    }

    /// <summary>
    /// A const field that a case label of another file needs as a constant is not reported; a const field nothing needs is
    /// reported once, at its line.
    /// </summary>
    [Fact]
    public void AConstFieldThatAnotherFileNeedsAsAConstantIsNotReported()
    {
        var limits = ReviewSources.Class("Limits", "public const int Needed = 1;", "public const int Free = 2;");
        var picker = ReviewSources.Class("Picker", PickBy("Limits.Needed"));

        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("whole-const");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.FieldNeededAsConstant), new FileText("src/Limits.cs", limits), new FileText("src/Picker.cs", picker));
            repository.Commit("a const field that a case label of another file needs");

            var review = sandbox.RunProgram(repository.Folder, "review", "--all");

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"src/Limits.cs({ReviewSources.LineOf(limits, "Free")},", review.Output, StringComparison.Ordinal);
            Assert.Equal(1, RuleHits.Count(review.Output, "CR19-1"));
            Assert.DoesNotContain("Needed", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A review of a whole folder keeps no private copy of the repository and no kept answers in the program's data folder.
    /// </summary>
    [Fact]
    public void AReviewOfAWholeFolderLeavesNoCopyInTheDataFolder()
    {
        var source = ReviewSources.Class("Core", ReviewSources.Add);

        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("whole-data");

            Directory.CreateDirectory(sandbox.DataFolder);
            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", source));
            repository.Commit("a small project");

            var review = sandbox.RunProgram(repository.Folder, "review", "--all");

            Assert.True(review.ExitCode == 0, $"Expected the review to pass, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Empty(Directory.GetDirectories(sandbox.DataFolder));
        }
    }

    private static string RouteOver(string parameter, string label)
    {
        return $"public int Route({parameter})\n{{\n    switch(mode)\n    {{\n        case {label}:\n            return 1;\n    }}\n\n    return 0;\n}}";
    }

    private static string PickBy(string label)
    {
        return $"public int Pick(int value)\n{{\n    switch(value)\n    {{\n        case {label}:\n            return 1;\n    }}\n\n    return 0;\n}}";
    }
}