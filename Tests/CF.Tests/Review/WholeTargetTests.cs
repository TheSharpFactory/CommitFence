using System;
using System.Collections.Generic;
using System.IO;
using CF.Cli.Commands;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Review;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// "commitfence review --all": which folder or project file it takes for the target, which files of the last commit that
/// makes, what makes a target wrong, what the arguments may and may not hold, and when it says that work is not
/// committed.
/// </summary>
public sealed class WholeTargetTests
{
    private static readonly Dictionary<string, string> _headFiles = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["README.md"] = "readme\n",
        ["src/App/App.csproj"] = ReviewSources.ProjectFile,
        ["src/App/Program.cs"] = ReviewSources.Class("Program", ReviewSources.Add),
        ["src/App/Util/Helper.cs"] = ReviewSources.Class("Helper", ReviewSources.Twice),
        ["src/Lib/Lib.csproj"] = ReviewSources.ProjectFile,
        ["src/Lib/Lib.cs"] = ReviewSources.Class("Lib", ReviewSources.Add)
    };

    private static readonly WholeArgumentsCase[] _validWholeArguments = new WholeArgumentsCase[]
    {
        new WholeArgumentsCase("review --all", string.Empty, null),
        new WholeArgumentsCase("review --all src/App", "src/App", null),
        new WholeArgumentsCase("review src/App --all", "src/App", null),
        new WholeArgumentsCase("review --all --settings rules.json src/App", "src/App", "rules.json"),
        new WholeArgumentsCase("review src/App --settings rules.json --all", "src/App", "rules.json")
    };

    private static readonly string[] _invalidWholeArguments = new string[]
    {
        "review --all --hook pre-push origin https://example.invalid/origin",
        "review --all --staged",
        "review --all --base main",
        "review --all --head main",
        "review --all --files a.cs",
        "review --all src other",
        "review --all --all",
        "review --all --settings"
    };

    /// <summary>
    /// Whole-review target resolution selects the expected committed files for repository roots, subfolders, and project files.
    /// </summary>
    /// <param name="currentFolder">The working directory relative to the repository root.</param>
    /// <param name="target">The target argument passed to <c>review --all</c>.</param>
    /// <param name="expectedPaths">The expected committed file paths separated by <c>|</c>.</param>
    [Theory]
    [InlineData("src/App", "", "README.md|src/App/App.csproj|src/App/Program.cs|src/App/Util/Helper.cs|src/Lib/Lib.cs|src/Lib/Lib.csproj", TestDisplayName = "an omitted target, from a subdirectory, takes every tracked file")]
    [InlineData("src/App", "../Lib", "src/Lib/Lib.cs|src/Lib/Lib.csproj", TestDisplayName = "a relative sibling folder")]
    [InlineData("", "src/App/app.CSPROJ", "src/App/App.csproj|src/App/Program.cs|src/App/Util/Helper.cs", TestDisplayName = "a project file written in other letters")]
    [InlineData("", "src/App/Util", "src/App/Util/Helper.cs", TestDisplayName = "a nested folder")]
    public void WholeTargetSelectsCommittedFiles(string currentFolder, string target, string expectedPaths)
    {
        using(var harness = new ReviewHarness())
        {
            harness.Fake.AddCommit("head", _headFiles);
            harness.Fake.Name("HEAD", "head");
            harness.Fake.ForbidDiffs = true;
            var languages = new List<ILanguage> { new TestLanguage(new FakeToolchain()) };
            var targetPath = target.Length == 0 ? string.Empty : Path.GetFullPath(target, Path.Combine(harness.RepositoryFolder, currentFolder));

            var changeSet = Assert.Single(new ChangeResolver(harness.Fake, languages).Resolve(harness.Fake.Repository, ReviewScope.ForWholeFolder(targetPath)));

            Assert.Equal(SplitBy(expectedPaths, '|'), FilePaths(changeSet.Files));
            Assert.True(changeSet.IsWholeReview);
            foreach(var file in changeSet.Files)
            {
                Assert.Equal(ChangeStatus.Added, file.Status);
            }

            foreach(var file in changeSet.Files)
            {
                Assert.True(Assert.Single(file.ChangedLines).IsWholeFile);
            }

            Assert.Empty(harness.Fake.Diffs);
        }
    }

    /// <summary>
    /// Resolving a staged or whole-folder review reads <c>HEAD</c> once and records that commit even if <c>HEAD</c> moves immediately afterward.
    /// </summary>
    [Fact]
    public void ReviewNamesTheCommitItReadWhenTheLastCommitMovesDuringIt()
    {
        using(var harness = new ReviewHarness())
        {
            harness.Fake.AddCommit("first", _headFiles);
            harness.Fake.AddCommit("second", _headFiles, "first");
            var languages = new List<ILanguage> { new TestLanguage(new FakeToolchain()) };
            var resolver = new ChangeResolver(harness.Fake, languages);
            var moveHead = new MoveHeadToCommit(harness.Fake, "second");
            var scopes = new ReviewScope[] { ReviewScope.ForStaged(), ReviewScope.ForWholeFolder(string.Empty) };

            foreach(var scope in scopes)
            {
                harness.Fake.Name("HEAD", "first");
                harness.Fake.AfterHeadRead = moveHead.Run;
                harness.Fake.StagedTree = FakeGit.TreeIdOf("first");
                var readsBefore = harness.Fake.HeadReads;

                var changeSet = Assert.Single(resolver.Resolve(harness.Fake.Repository, scope));

                Assert.Equal(FakeGit.IdOf("first"), changeSet.Commit);
                Assert.Equal(1, harness.Fake.HeadReads - readsBefore);
            }
        }
    }

    /// <summary>
    /// Invalid targets or unborn repositories stop <c>review --all</c> before running any toolchain or moving snapshots.
    /// </summary>
    /// <param name="scenario">The invalid target scenario under test.</param>
    /// <param name="expectedExit">The expected CLI exit code.</param>
    [Theory]
    [InlineData("OutsideTheRepository", ExitCode.BadSettingsOrUsage)]
    [InlineData("AbsentFromTheCommit", ExitCode.BadSettingsOrUsage)]
    [InlineData("TrackedSourceFile", ExitCode.BadSettingsOrUsage)]
    [InlineData("AmbiguousLetterCase", ExitCode.BadSettingsOrUsage)]
    [InlineData("RepositoryWithoutACommit", ExitCode.Incomplete)]
    public void InvalidWholeTargetCannotStartAReview(string scenario, ExitCode expectedExit)
    {
        var toolchain = new FakeToolchain();

        using(var harness = new ReviewHarness())
        {
            harness.Languages = new List<ILanguage> { new TestLanguage(toolchain) };
            var files = new Dictionary<string, string>(_headFiles, StringComparer.Ordinal) { ["src/lib/other.cs"] = ReviewSources.Class("Other", ReviewSources.Add), ["src/Lib/Lib.cs"] = ReviewSources.Class("Lib", ReviewSources.Add) };

            if(string.CompareOrdinal(scenario, "RepositoryWithoutACommit") != 0)
            {
                harness.Fake.AddCommit("head", files);
                harness.Fake.Name("HEAD", "head");
            }

            var target = TargetForScenario(harness, scenario);
            var arguments = target.Length == 0 ? new string[] { "review", "--all" } : new string[] { "review", "--all", target };

            var outcome = harness.Run(arguments);

            Assert.Equal(expectedExit, outcome.ExitCode);
            Assert.Empty(toolchain.Requests);
            Assert.Empty(harness.FakeSnapshotStore.Moves);
            if(string.CompareOrdinal(scenario, "AmbiguousLetterCase") == 0)
            {
                Assert.Contains("'src/Lib'", outcome.Text, StringComparison.Ordinal);
                Assert.Contains("'src/lib'", outcome.Text, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// CLI argument parsing accepts valid <c>--all</c> target and settings orderings and rejects conflicting mode flags or extra targets.
    /// </summary>
    [Fact]
    public void WholeArgumentsBindOneTargetAndRejectConflicts()
    {
        foreach(var row in _validWholeArguments)
        {
            var result = ReviewArguments.Parse(SplitBy(row.Arguments, ' '));
            var arguments = result.Arguments;

            Assert.True(arguments != null, row.Arguments + ": " + result.Error);
            Assert.Equal(ReviewMode.All, arguments.Mode);
            Assert.Equal(row.Target, arguments.Target);
            Assert.Equal(row.Settings, arguments.SettingsPath);
        }

        foreach(var row in _invalidWholeArguments)
        {
            var result = ReviewArguments.Parse(SplitBy(row, ' '));

            Assert.True(result.Arguments == null, row + " was accepted");
            Assert.NotEmpty(result.Error);
        }
    }

    /// <summary>
    /// Uncommitted-work notices during whole-folder review reflect only dirty files inside the selected folder.
    /// </summary>
    /// <param name="editedPath">The dirty file path, or null when the working tree is clean.</param>
    /// <param name="expectedNotice">Whether an uncommitted-work notice is expected for <c>src/App</c>.</param>
    [Theory]
    [InlineData(null, false, TestDisplayName = "nothing is uncommitted")]
    [InlineData("docs/guide.md", false, TestDisplayName = "only a file outside the folder is edited")]
    [InlineData("src/App/Program.cs", true, TestDisplayName = "a file inside the folder is edited")]
    public void DirtyWorkNoticeIsLimitedToTheSelectedFolder(string editedPath, bool expectedNotice)
    {
        using(var harness = new ReviewHarness())
        {
            harness.Fake.AddCommit("head", _headFiles);
            harness.Fake.Name("HEAD", "head");
            harness.Fake.HasWork = new EditedPathWorkCheck(editedPath).HasWork;
            var languages = new List<ILanguage> { new TestLanguage(new FakeToolchain()) };
            var repository = harness.Fake.Repository;
            var resolver = new WholeFolderResolver(harness.Fake, repository, new ChangeSetBuilder(harness.Fake, repository, languages), languages);

            var changeSet = resolver.Resolve(Path.Combine(repository.WorkFolder, "src", "App"));

            Assert.Equal(expectedNotice, changeSet.HasUncommittedWork);
            Assert.Equal("src/App", Assert.Single(harness.Fake.UncommittedChecks));
        }
    }

    private static string[] SplitBy(string text, char separator)
    {
        var parts = new List<string>();
        var remaining = text.AsSpan();

        while(true)
        {
            var end = remaining.IndexOf(separator);
            var part = end < 0 ? remaining : remaining.Slice(0, end);

            parts.Add(part.ToString());
            if(end < 0)
                break;

            remaining = remaining.Slice(end + 1);
        }

        return parts.ToArray();
    }

    private static string[] FilePaths(IReadOnlyList<ChangedFile> files)
    {
        var paths = new string[files.Count];

        for(var i = 0; i < files.Count; i++)
        {
            paths[i] = files[i].Path;
        }

        return paths;
    }

    private static string TargetForScenario(ReviewHarness harness, string scenario)
    {
        if(string.CompareOrdinal(scenario, "OutsideTheRepository") == 0)
            return Path.Combine(harness.Scratch, "elsewhere");

        if(string.CompareOrdinal(scenario, "AbsentFromTheCommit") == 0)
            return "src/Missing";

        if(string.CompareOrdinal(scenario, "TrackedSourceFile") == 0)
            return "src/App/Program.cs";

        if(string.CompareOrdinal(scenario, "AmbiguousLetterCase") == 0)
            return "src/LIB";

        return string.Empty;
    }
}