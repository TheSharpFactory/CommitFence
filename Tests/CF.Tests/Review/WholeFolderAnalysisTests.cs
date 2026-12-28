using System;
using System.IO;
using CF.Core.Ports;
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
    /// Files that git tracks under folders named bin and obj are left out of a review of the repository, of the folder that
    /// holds one and of that folder itself, without a setting that says so; only how many is said, and the file beside them
    /// is judged.
    /// </summary>
    [Fact]
    public void AFileTrackedUnderAFolderNamedBinOrObjIsLeftOut()
    {
        var beside = ReviewSources.Class("Beside", ReviewSources.SignBad);

        using(var sandbox = new GitSandbox())
        {
            var repository = RepositoryWithTrackedOutput(sandbox, "whole-bin");

            repository.Write("tools/binary/Beside.cs", beside);
            repository.Commit("a breach beside the folders a build writes to");

            var whole = sandbox.RunProgram(repository.Folder, "review", "--all");
            var tools = sandbox.RunProgram(repository.Folder, "review", "--all", "tools");
            var output = sandbox.RunProgram(repository.Folder, "review", "--all", "tools/bin");

            AssertOnlyBreach(whole, $"tools/binary/Beside.cs({ReviewSources.LineOf(beside, "if(x > 0)")},");
            Assert.Contains("2 files excluded by folder settings.", whole.Output, StringComparison.Ordinal);
            AssertOnlyBreach(tools, $"tools/binary/Beside.cs({ReviewSources.LineOf(beside, "if(x > 0)")},");
            Assert.Contains("1 file excluded by folder settings.", tools.Output, StringComparison.Ordinal);
            AssertLeftOut(output, 1);
        }
    }

    /// <summary>
    /// The same tracked files are left out when they are named, also with the settings file in another folder of the
    /// repository, and when they are changed, staged or committed.
    /// </summary>
    [Fact]
    public void AFileUnderAFolderNamedBinOrObjIsLeftOutWhenItIsNamedOrChanged()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = RepositoryWithTrackedOutput(sandbox, "named-bin");

            repository.Write("config/commitfence.json", ReviewSources.Settings(ReviewSources.Team010));
            repository.Commit("the same settings in a folder");

            AssertLeftOut(sandbox.RunProgram(repository.Folder, "review", "--files", "tools/bin/Gen.cs", "obj/Model.cs"), 2);
            AssertLeftOut(sandbox.RunProgram(repository.Folder, "review", "--files", "obj/Model.cs", "--settings", "config/commitfence.json"), 1);

            repository.Write("obj/Model.cs", ReviewSources.Class("Model", ReviewSources.SignBad, ReviewSources.Add));
            AssertLeftOut(sandbox.RunProgram(repository.Folder, "review", "--unstaged"), 1);

            repository.Git("add", "-u");
            AssertLeftOut(sandbox.RunProgram(repository.Folder, "review", "--staged"), 1);

            repository.Commit("a change to a file a build writes");
            AssertLeftOut(sandbox.RunProgram(repository.Folder, "review", "--base", "HEAD~1"), 1);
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

    /// <summary>
    /// A committed project with a clean file, and a breach tracked under a folder named bin and under one named obj.
    /// </summary>
    private static SandboxRepository RepositoryWithTrackedOutput(GitSandbox sandbox, string name)
    {
        var repository = sandbox.CreateRepository(name);

        repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", ReviewSources.Class("Core", ReviewSources.SignOk)));
        repository.Write("tools/bin/Gen.cs", ReviewSources.Class("Gen", ReviewSources.SignBad));
        repository.Write("obj/Model.cs", ReviewSources.Class("Model", ReviewSources.SignBad));
        repository.Git("add", "-f", "tools/bin/Gen.cs", "obj/Model.cs");
        repository.Commit("a clean file and two breaches under folders a build writes to");

        return repository;
    }

    private static void AssertOnlyBreach(ProcessResult review, string place)
    {
        Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
        Assert.Contains(place, review.Output, StringComparison.Ordinal);
        Assert.Equal(1, RuleHits.Count(review.Output, "TEAM010"));
    }

    private static void AssertLeftOut(ProcessResult review, int count)
    {
        var note = count == 1 ? "1 file excluded by folder settings." : $"{count} files excluded by folder settings.";

        Assert.True(review.ExitCode == 0, $"Expected the review to pass, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
        Assert.Contains(note, review.Output, StringComparison.Ordinal);
        Assert.Equal(0, RuleHits.Count(review.Output, "TEAM010"));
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