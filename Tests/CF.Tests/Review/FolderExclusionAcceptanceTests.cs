using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using CF.Cli.Console;
using CF.Core.Ports;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// Excluded folders as a user meets them: the program built from these sources, started as its own process on a disposable
/// repository. A project below src holds a file that breaks a method rule, a folder named Generated with a file that breaks it
/// and a file that does not parse, and a sibling folder named GeneratedCode whose file breaks it too. The folder is excluded
/// and included again only through "commitfence settings", and every review reads its findings and coverage from the SARIF
/// log it writes beside the plain text.
/// </summary>
public sealed class FolderExclusionAcceptanceTests
{
    private static string Pattern { get; } = "**/Generated";

    private static string ProjectPath { get; } = "src/Lib/Lib.csproj";

    private static string OrderPath { get; } = "src/Lib/Order.cs";

    private static string MadePath { get; } = "src/Lib/Generated/Made.cs";

    private static string BrokenPath { get; } = "src/Lib/Generated/Broken.cs";

    private static string KeptPath { get; } = "src/Lib/GeneratedCode/Kept.cs";

    private static string ExcludedHeading { get; } = "Excluded folders (review --all and folder reviews in the app leave them out):";

    private static string ExcludedNote { get; } = "2 files excluded by folder settings.";

    private static string MethodA { get; } = "public int A(int x)\n{\n    return x;\n}\n";

    private static string MethodB { get; } = "public int B(int x)\n{\n    return x + 1;\n}\n";

    private static string MethodC { get; } = "public int C(int x)\n{\n    return x + 2;\n}\n";

    private static string Order { get; } = ReviewSources.Class("Order", MethodA);

    private static string Made { get; } = ReviewSources.Class("Made", MethodA);

    private static string MadeStaged { get; } = ReviewSources.Class("Made", MethodA, MethodB);

    private static string MadeWorking { get; } = ReviewSources.Class("Made", MethodA, MethodB, MethodC);

    private static string Kept { get; } = ReviewSources.Class("Kept", MethodA);

    private static string Broken { get; } = "namespace Demo;\n\npublic class Broken\n{\n    public int A(int x\n    {\n        return x +;\n";

    private static string BlockOrder
    {
        get { return Place(OrderPath, ReviewSources.LineOf(Order, "public int A"), "error DOC1"); }
    }

    private static string BlockKept
    {
        get { return Place(KeptPath, ReviewSources.LineOf(Kept, "public int A"), "error DOC1"); }
    }

    private static string BlockMade
    {
        get { return Place(MadePath, ReviewSources.LineOf(Made, "public int A"), "error DOC1"); }
    }

    /// <summary>
    /// Before the folder is excluded, review --all reports the breach under Generated and says the file that does not parse
    /// could not be reviewed. "settings exclude-folder" saves the pattern, which "settings show" then lists; with it saved,
    /// review --all of the whole repository, of src and of the project file reports only the breaches outside Generated, the
    /// sibling GeneratedCode included, counts only the files it read, and ends with no incomplete part. "settings
    /// include-folder" removes the pattern again and the next review --all reports what the first one did.
    /// </summary>
    [Fact]
    public void ASavedExclusionLeavesTheFolderOutOfEveryTargetOfReviewAllUntilItIsRemoved()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "targets");
            var root = repository.Folder;

            AssertWholeRepositoryReviewed(sandbox, root);
            Assert.DoesNotContain(ExcludedHeading, Settings(sandbox, root, "show").Output, StringComparison.Ordinal);

            var excluded = Settings(sandbox, root, "exclude-folder", Pattern);

            Assert.Contains("Excluded folder '" + Pattern + "'", excluded.Output, StringComparison.Ordinal);
            Assert.Equal(new string[] { Pattern }, SavedFolders(repository));
            Assert.Contains(ExcludedHeading + "\n  " + Pattern + "\n", Settings(sandbox, root, "show").Output.ReplaceLineEndings("\n"), StringComparison.Ordinal);

            var targets = new string[] { string.Empty, "src", ProjectPath };
            var scopes = new string[] { "the whole of the repository,", "the whole of src,", "the whole of src/Lib," };

            for(var i = 0; i < targets.Length; i++)
            {
                var review = Review(sandbox, root, ReviewAllArguments(targets[i]));
                var run = ReadRun(sandbox);
                var what = "review --all " + targets[i];

                Assert.True(review.ExitCode == 1, Describe(what, review));
                Assert.Equal(new string[] { BlockKept, BlockOrder }, SarifPlaces(run));
                Assert.DoesNotContain("/Generated/", review.Output, StringComparison.Ordinal);
                Assert.StartsWith(scopes[i], run.Properties.Summary, StringComparison.Ordinal);
                Assert.Contains("3 of 3 files reviewed: 2 blocking, 0 warning.", run.Properties.Summary, StringComparison.Ordinal);
                Assert.Contains(ExcludedNote, run.Properties.Summary, StringComparison.Ordinal);
                Assert.Contains(ExcludedNote, review.Output, StringComparison.Ordinal);
                Assert.Equal(3, run.Properties.Coverage.Reviewed);
                Assert.Empty(run.Properties.Coverage.Entries);
                Assert.Equal("blocked", run.Properties.Outcome);
                Assert.True(Assert.Single(run.Invocations).ExecutionSuccessful, what + " says it did not run to its end");
            }

            var included = Settings(sandbox, root, "include-folder", Pattern);

            Assert.Contains("Removed the exclusion '" + Pattern + "'", included.Output, StringComparison.Ordinal);
            Assert.Empty(SavedFolders(repository));
            Assert.DoesNotContain(ExcludedHeading, Settings(sandbox, root, "show").Output, StringComparison.Ordinal);
            AssertWholeRepositoryReviewed(sandbox, root);
        }
    }

    /// <summary>
    /// With the folder excluded and the settings committed, review --files of the file under Generated, review --staged of a
    /// staged method in it and review --unstaged of a method edited afterwards each judge that file, while review --all still
    /// leaves it out.
    /// </summary>
    [Fact]
    public void FilesStagedAndUnstagedReviewsStillJudgeAFileInTheExcludedFolder()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "changes");
            var root = repository.Folder;

            Settings(sandbox, root, "exclude-folder", Pattern);
            repository.Commit("exclude the generated code");

            var named = Review(sandbox, root, "review", "--files", MadePath);

            Assert.True(named.ExitCode == 1, Describe("review --files", named));
            Assert.Equal(new string[] { BlockMade }, SarifPlaces(ReadRun(sandbox)));

            repository.Write(MadePath, MadeStaged);
            repository.Git("add", MadePath);

            var staged = Review(sandbox, root, "review", "--staged");

            Assert.True(staged.ExitCode == 1, Describe("review --staged", staged));
            Assert.Equal(new string[] { Place(MadePath, ReviewSources.LineOf(MadeStaged, "public int B"), "error DOC1") }, SarifPlaces(ReadRun(sandbox)));

            repository.Write(MadePath, MadeWorking);

            var unstaged = Review(sandbox, root, "review", "--unstaged");

            Assert.True(unstaged.ExitCode == 1, Describe("review --unstaged", unstaged));
            Assert.Equal(new string[] { Place(MadePath, ReviewSources.LineOf(MadeWorking, "public int C"), "error DOC1") }, SarifPlaces(ReadRun(sandbox)));

            var whole = Review(sandbox, root, ReviewAllArguments(string.Empty));

            Assert.True(whole.ExitCode == 1, Describe("review --all", whole));
            Assert.Equal(new string[] { BlockKept, BlockOrder }, SarifPlaces(ReadRun(sandbox)));
        }
    }

    /// <summary>
    /// Review --all with no folder excluded: the three breaches, four of the five C# and project files reviewed, and the file
    /// that does not parse named as the one part that failed.
    /// </summary>
    private static void AssertWholeRepositoryReviewed(GitSandbox sandbox, string root)
    {
        var review = Review(sandbox, root, ReviewAllArguments(string.Empty));
        var run = ReadRun(sandbox);

        Assert.True(review.ExitCode == 1, Describe("review --all with nothing excluded", review));
        Assert.Equal(new string[] { BlockMade, BlockKept, BlockOrder }, SarifPlaces(run));
        Assert.Contains("4 of 5 files reviewed: 3 blocking, 0 warning.", run.Properties.Summary, StringComparison.Ordinal);
        Assert.Equal(4, run.Properties.Coverage.Reviewed);
        Assert.DoesNotContain("excluded", run.Properties.Summary, StringComparison.Ordinal);
        Assert.DoesNotContain("excluded", review.Output, StringComparison.Ordinal);

        var failed = Assert.Single(run.Properties.Coverage.Entries);

        Assert.Equal(BrokenPath, failed.What);
        Assert.Equal("failed", failed.Status);
    }

    /// <summary>
    /// The settings with the documentation rule, the project below src, and the files of its three folders, committed.
    /// </summary>
    private static SandboxRepository CommittedRepository(GitSandbox sandbox, string name)
    {
        var repository = sandbox.CreateRepository(name);

        repository.Write(".gitignore", "bin/\nobj/\n");
        repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.Documented));
        repository.Write(ProjectPath, ReviewSources.ProjectFile + "\n");
        repository.Write(OrderPath, Order);
        repository.Write(MadePath, Made);
        repository.Write(BrokenPath, Broken);
        repository.Write(KeptPath, Kept);
        repository.Commit("initial");

        return repository;
    }

    private static string[] ReviewAllArguments(string target)
    {
        if(target.Length == 0)
            return new string[] { "review", "--all" };

        return new string[] { "review", "--all", target };
    }

    private static ProcessResult Settings(GitSandbox sandbox, string folder, params string[] arguments)
    {
        var all = new List<string> { "settings" };

        all.AddRange(arguments);

        var result = sandbox.RunProgram(folder, all.ToArray());

        Assert.True(result.ExitCode == 0, Describe("settings " + string.Join(' ', arguments), result));

        return result;
    }

    /// <summary>
    /// Runs the review with a SARIF log written outside the repository; the plain text stays on the console.
    /// </summary>
    private static ProcessResult Review(GitSandbox sandbox, string folder, params string[] arguments)
    {
        var report = ReportPath(sandbox);
        var all = new List<string>(arguments) { "--format", "sarif", "--output", report };

        File.Delete(report);

        return sandbox.RunProgram(folder, all.ToArray());
    }

    private static string ReportPath(GitSandbox sandbox)
    {
        return Path.Combine(sandbox.Root, "review.sarif");
    }

    private static SarifRun ReadRun(GitSandbox sandbox)
    {
        var log = Assert.IsType<SarifLog>(JsonSerializer.Deserialize(File.ReadAllText(ReportPath(sandbox)), SarifJsonContext.Default.SarifLog));

        return Assert.Single(log.Runs);
    }

    /// <summary>
    /// The patterns commitfence.json holds under excludeFolders, in their order; none when the key is not there.
    /// </summary>
    private static List<string> SavedFolders(SandboxRepository repository)
    {
        var folders = new List<string>();

        using(var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(repository.Folder, "commitfence.json"))))
        {
            if(!document.RootElement.TryGetProperty("excludeFolders", out var saved))
                return folders;

            foreach(var folder in saved.EnumerateArray())
            {
                folders.Add(folder.GetString());
            }
        }

        return folders;
    }

    /// <summary>
    /// Each result of the SARIF run as its path, its line and its severity and rule, in path order.
    /// </summary>
    private static List<string> SarifPlaces(SarifRun run)
    {
        var places = new List<string>();

        foreach(var result in run.Results)
        {
            var location = Assert.Single(result.Locations).PhysicalLocation;

            places.Add(Place(location.ArtifactLocation.Uri, location.Region.StartLine, result.Level + " " + result.RuleId));
        }

        places.Sort(string.CompareOrdinal);

        return places;
    }

    private static string Place(string path, int line, string severityAndRule)
    {
        return path + ":" + line.ToString(CultureInfo.InvariantCulture) + " " + severityAndRule;
    }

    private static string Describe(string what, ProcessResult result)
    {
        var text = new StringBuilder();

        text.Append(what).Append(" ended with ").Append(result.ExitCode.ToString(CultureInfo.InvariantCulture)).Append(':').Append(Environment.NewLine);
        text.Append(result.Output).Append(result.Error);

        return text.ToString();
    }
}