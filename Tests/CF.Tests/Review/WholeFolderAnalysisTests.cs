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
    private static string ConstOnlyWhereNeeded { get; } = /*lang=json,strict*/ """
        {
            "id": "CONST1",
            "language": "csharp",
            "for": "field",
            "severity": "block",
            "title": "A const field only where the language needs a constant",
            "where": { "isConst": true },
            "require": { "neededAsConstant": true }
        }
        """;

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
    /// A case label needs a const field of a second file, whose initializer names a const field of a third: a rule that
    /// requires a const field to be needed reports only the one nothing needs, and a breach of another rule is reported once
    /// in the file with the case label and once in a file with const fields.
    /// </summary>
    [Fact]
    public void ANeedForAConstantReachesThroughTheConstFieldsOfOtherFiles()
    {
        var lowest = ReviewSources.Class("Lowest", "public const int Start = 1;", "public const int Unused = 2;", ReviewSources.SignBad);
        var middle = ReviewSources.Class("Middle", "public const int Next = Lowest.Start + 1;");
        var picker = ReviewSources.Class("Picker", PickBy("Middle.Next"), ReviewSources.SignBad);

        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("whole-const-chain");

            repository.WriteProject(ReviewSources.Settings(ConstOnlyWhereNeeded, ReviewSources.Team010), new FileText("src/Lowest.cs", lowest), new FileText("src/Middle.cs", middle), new FileText("src/Picker.cs", picker));
            repository.Commit("const fields that need one another across files");

            var review = sandbox.RunProgram(repository.Folder, "review", "--all");

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"src/Lowest.cs({ReviewSources.LineOf(lowest, "Unused")},5): error CONST1:", review.Output, StringComparison.Ordinal);
            Assert.Equal(1, RuleHits.Count(review.Output, "CONST1"));

            Assert.Contains($"src/Lowest.cs({ReviewSources.LineOf(lowest, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.Contains($"src/Picker.cs({ReviewSources.LineOf(picker, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.Equal(2, RuleHits.Count(review.Output, "TEAM010"));
        }
    }

    /// <summary>
    /// Files that git tracks under folders named bin and obj, which the analysis of a whole folder does not read, are judged
    /// each on its own, in a review of the repository and of the folder that holds one, and the review says so.
    /// </summary>
    [Fact]
    public void AFileTrackedUnderAFolderNamedBinOrObjIsJudged()
    {
        var generator = ReviewSources.Class("Gen", ReviewSources.SignBad);
        var model = ReviewSources.Class("Model", ReviewSources.Add, ReviewSources.SignBad);

        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("whole-bin");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", ReviewSources.Class("Core", ReviewSources.SignOk)));
            repository.Write("tools/bin/Gen.cs", generator);
            repository.Write("obj/Model.cs", model);
            repository.Git("add", "-f", "tools/bin/Gen.cs", "obj/Model.cs");
            repository.Commit("a clean file and two breaches under folders a build writes to");

            var whole = sandbox.RunProgram(repository.Folder, "review", "--all");
            var tools = sandbox.RunProgram(repository.Folder, "review", "--all", "tools");

            Assert.True(whole.ExitCode == 1, $"Expected the review to block, but it exited with {whole.ExitCode}:{Environment.NewLine}{whole.Output}{whole.Error}");
            Assert.Contains($"tools/bin/Gen.cs({ReviewSources.LineOf(generator, "if(x > 0)")},", whole.Output, StringComparison.Ordinal);
            Assert.Contains($"obj/Model.cs({ReviewSources.LineOf(model, "if(x > 0)")},", whole.Output, StringComparison.Ordinal);
            Assert.Equal(2, RuleHits.Count(whole.Output, "TEAM010"));
            Assert.Contains("2 files are not among those the reading of the whole folder takes in, so they were judged one at a time", whole.Output, StringComparison.Ordinal);

            Assert.True(tools.ExitCode == 1, $"Expected the review to block, but it exited with {tools.ExitCode}:{Environment.NewLine}{tools.Output}{tools.Error}");
            Assert.Contains($"tools/bin/Gen.cs({ReviewSources.LineOf(generator, "if(x > 0)")},", tools.Output, StringComparison.Ordinal);
            Assert.Contains("tools/bin/Gen.cs is not among the files the reading of the whole folder takes in, so it was judged on its own", tools.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A review of a whole folder keeps nothing in the program's data folder.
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