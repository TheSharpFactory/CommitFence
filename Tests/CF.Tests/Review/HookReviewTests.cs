using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Texts;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The pre-push hook command, "commitfence review --hook pre-push", over a repository in memory: what it does with the
/// settings the pushed tree holds, with the lines git gives it (or none), and with a push that changes only the settings.
/// </summary>
public sealed class HookReviewTests
{
    private static string RemoteName { get; } = "origin";
    private static readonly string[] _hookArguments = new string[] { "review", "--hook", "pre-push", RemoteName, "https://example.invalid/origin" };
    private static readonly string[] _promptHookArguments = new string[] { "review", "--hook", "pre-push", RemoteName, "https://example.invalid/origin", "--format", "prompt" };

    private int _locksAsked;

    private static readonly HookSettingsReviewCase[] _hookSettingsCases = new HookSettingsReviewCase[]
    {
        new HookSettingsReviewCase
        {
            Name = "a minimum the program does not meet is told before an unknown key is, and before a push of no code is skipped",
            Settings = /*lang=json,strict*/ "{ \"requires\": \"99.0.0.0\", \"unknownRootKey\": 1, \"rules\": [] }",
            Change = "readme",
            ExpectedExit = ExitCode.Incomplete,
            ExpectedText = "99.0.0.0"
        },
        new HookSettingsReviewCase
        {
            Name = "a minimum the program meets still has the change judged by the rule",
            Settings = "{ \"requires\": \"1.0.0.0\", \"rules\": [" + ReviewSources.Team010 + "] }",
            Change = "breach",
            ExpectedExit = ExitCode.Blocked,
            ExpectedText = "TEAM010"
        },
        new HookSettingsReviewCase
        {
            Name = "an unknown key of the settings is named",
            Settings = /*lang=json,strict*/ "{ \"requires\": \"1.0.0.0\", \"unknownRootKey\": true, \"rules\": [] }",
            Change = "clean",
            ExpectedExit = ExitCode.BadSettingsOrUsage,
            ExpectedText = "unknownRootKey"
        },
        new HookSettingsReviewCase
        {
            Name = "a minimum that is not a version is named",
            Settings = /*lang=json,strict*/ "{ \"requires\": \"1-2\", \"rules\": [] }",
            Change = "clean",
            ExpectedExit = ExitCode.BadSettingsOrUsage,
            ExpectedText = "1-2"
        }
    };

    /// <summary>
    /// The hook settings case names evaluated by <see cref="HookReviewHonorsRepositorySettingsBeforeSkippingOrJudgingChanges"/>.
    /// </summary>
    public static TheoryData<string> HookSettingsCaseNames { get; } = NamedCases.Names(_hookSettingsCases);

    /// <summary>
    /// Quick review mode reviews files on disk across staged, hook, and files forms without running a build.
    /// </summary>
    /// <param name="form">The CLI review target flag under test.</param>
    [Theory]
    [InlineData("--staged")]
    [InlineData("--hook")]
    [InlineData("--files")]
    public void QuickReviewReadsFilesAndLeavesTheBuildOut(string form)
    {
        using(var harness = new ReviewHarness())
        {
            var toolchain = new FakeToolchain();

            harness.Languages = new List<ILanguage> { new TestLanguage(toolchain) };
            var contents = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["Example.cs"] = "internal class Example {}",
                ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010, ReviewSources.Team011)
            };

            harness.Fake.AddCommit("index", contents);
            harness.Fake.StagedTree = FakeGit.TreeIdOf("index");
            foreach(var entry in contents)
            {
                File.WriteAllText(Path.Combine(harness.RepositoryFolder, entry.Key), entry.Value);
            }

            var result = RunQuickReview(harness, form);

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Contains("1 of 1 files reviewed", result.Output, StringComparison.Ordinal);
            Assert.Contains("Quick review left out the build", result.Output, StringComparison.Ordinal);
            Assert.Empty(toolchain.Requests);
        }
    }

    /// <summary>
    /// A review without a build judges what is staged and not what the working folder holds now: it moves no private copy and
    /// never asks for the review lock. The staged content is clean and the file on disk is not, so the review passing shows
    /// that the staged content was read. The harness has no analysis of a language: the old reader reads the staged text,
    /// and the note of files judged by the analysis is not made.
    /// </summary>
    /// <param name="form">The CLI review target flag under test.</param>
    [Theory]
    [InlineData("--staged")]
    [InlineData("--hook")]
    public void QuickReviewJudgesWhatIsStagedNotTheWorkingFolderAndMovesNoCopy(string form)
    {
        using(var harness = new ReviewHarness())
        {
            var staged = ReviewSources.Class("Example", ReviewSources.SignOk);
            var onDisk = ReviewSources.Class("Example", ReviewSources.SignBad);
            var settings = ReviewSources.Settings(ReviewSources.Team010);

            harness.ReviewLock = new ProbedReviewLock(new NoReviewLock(), RememberLockAsked);
            harness.Fake.AddCommit("index", new Dictionary<string, string>(StringComparer.Ordinal) { ["Example.cs"] = staged, ["commitfence.json"] = settings });
            harness.Fake.StagedTree = FakeGit.TreeIdOf("index");
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "Example.cs"), onDisk);
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), settings);

            var result = RunQuickReview(harness, form);

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.DoesNotContain("TEAM010", result.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("as git holds", result.Output, StringComparison.Ordinal);
            Assert.Empty(harness.FakeSnapshotStore.Moves);
            Assert.Equal(0, _locksAsked);

            // a staged tree is compared with the index the caller works with
            Assert.Equal(TreeOrigin.StagedIndex, Assert.Single(harness.Fake.ComparisonOrigins));
        }
    }

    /// <summary>
    /// Hook review checks <c>requires</c> and unknown settings keys of the settings file in the working folder before skipping non-code pushes or judging rules.
    /// </summary>
    /// <param name="caseName">The name of the hook settings review case to run.</param>
    [Theory]
    [MemberData(nameof(HookSettingsCaseNames))]
    public void HookReviewHonorsRepositorySettingsBeforeSkippingOrJudgingChanges(string caseName)
    {
        var testCase = NamedCases.Find(_hookSettingsCases, caseName);
        var before = ReviewSources.Class("Core", ReviewSources.Add);
        var after = AfterSourceForChange(testCase.Change, before);

        using(var harness = new ReviewHarness())
        {
            harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = testCase.Settings, ["README.md"] = "first text\n", ["src/Core.cs"] = before });
            harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = testCase.Settings, ["README.md"] = string.CompareOrdinal(testCase.Change, "readme") == 0 ? "second text\n" : "first text\n", ["src/Core.cs"] = after }, "old");
            harness.Fake.RemoteTips.Add(FakeGit.IdOf("old"));

            // the settings are read from the working folder, which holds the pushed commit
            harness.WriteCommitToWorkFolder("new");

            var outcome = harness.RunWithInput(_hookArguments, PushLine("new", "old"));

            Assert.Equal(testCase.ExpectedExit, outcome.ExitCode);
            Assert.Contains(testCase.ExpectedText, outcome.Text, StringComparison.Ordinal);
            // The word may begin a sentence, so the letter case of its first letter is not part of what is checked.
            if(testCase.ExpectedExit == ExitCode.Incomplete)
                Assert.Contains("update", outcome.Text, StringComparison.OrdinalIgnoreCase);

            if(string.CompareOrdinal(testCase.Change, "breach") == 0)
                Assert.Contains($"src/Core.cs({ReviewSources.LineOf(after, "if(x > 0)")},", outcome.Text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// When two pushed refs touch the same path, the prompt renders the one rule text of the settings file in the working
    /// folder, whatever settings the refs hold, and each ref's own source excerpt.
    /// </summary>
    [Fact]
    public void PromptUsesTheWorkingFoldersRuleAndEachRefsSourceForTheSameFile()
    {
        using(var harness = new ReviewHarness())
        {
            var path = "src/Core.cs";
            var firstRule = ReviewSources.Team010.Replace("No braces", "First rule: no braces", StringComparison.Ordinal);
            var secondRule = ReviewSources.Team010.Replace("No braces", "Second rule: no braces", StringComparison.Ordinal);
            var workingRule = ReviewSources.Team010.Replace("No braces", "Working folder rule: no braces", StringComparison.Ordinal);
            var firstSource = ReviewSources.Class("Core", ReviewSources.SignBad.Replace("x > 0", "x > 1", StringComparison.Ordinal));
            var secondSource = ReviewSources.Class("Core", ReviewSources.SignBad.Replace("x > 0", "x > 2", StringComparison.Ordinal));

            harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010) });
            harness.Fake.AddCommit("first", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(firstRule), [path] = firstSource }, "old");
            harness.Fake.AddCommit("second", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(secondRule), [path] = secondSource }, "old");
            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), ReviewSources.Settings(workingRule));

            var outcome = harness.RunWithInput(_promptHookArguments, PushLine("first", "old") + "\n" + PushLine("second", "old").Replace("refs/heads/main", "refs/heads/topic", StringComparison.Ordinal));

            Assert.Equal(ExitCode.Blocked, outcome.ExitCode);

            var marker = "2 of 2";
            var output = outcome.Output.AsSpan();

            Assert.Equal(1, TextPieces.CountOf(output, marker));

            var cut = output.IndexOf(marker, StringComparison.Ordinal);
            var after = output.Slice(cut + marker.Length);
            var firstBlock = output.Slice(0, cut).ToString();
            var secondBlock = after.ToString();

            Assert.Contains("TEAM010: Working folder rule: no braces", firstBlock, StringComparison.Ordinal);
            Assert.Contains("x > 1", firstBlock, StringComparison.Ordinal);
            Assert.DoesNotContain("x > 2", firstBlock, StringComparison.Ordinal);
            Assert.Contains("TEAM010: Working folder rule: no braces", secondBlock, StringComparison.Ordinal);
            Assert.Contains("x > 2", secondBlock, StringComparison.Ordinal);
            Assert.DoesNotContain("First rule", outcome.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("Second rule", outcome.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Findings at the same file and line across three pushed refs remain distinct when their source differs: all are judged
    /// by the one settings file of the working folder, so a ref that holds other settings and the same source adds none.
    /// </summary>
    [Fact]
    public void FindingsOfDifferentRefsAreKeptWhenTheirSourceDiffers()
    {
        using(var harness = new ReviewHarness())
        {
            var path = "src/Core.cs";
            var withMessage = ReviewSources.Team010.Replace("\"title\":", "\"message\": \"Remove the braces\", \"title\":", StringComparison.Ordinal);
            var otherTitle = withMessage.Replace("No braces", "Braces are not allowed", StringComparison.Ordinal);
            var firstSource = ReviewSources.Class("Core", ReviewSources.SignBad.Replace("x > 0", "x > 1", StringComparison.Ordinal));
            var secondSource = ReviewSources.Class("Core", ReviewSources.SignBad.Replace("x > 0", "x > 2", StringComparison.Ordinal));

            harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(withMessage) });
            harness.Fake.AddCommit("first", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(withMessage), [path] = firstSource }, "old");
            harness.Fake.AddCommit("second", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(withMessage), [path] = secondSource }, "old");
            harness.Fake.AddCommit("third", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(otherTitle), [path] = firstSource }, "old");
            var input = PushLine("first", "old") + "\n" + PushLine("second", "old").Replace("refs/heads/main", "refs/heads/topic", StringComparison.Ordinal)
                + "\n" + PushLine("third", "old").Replace("refs/heads/main", "refs/heads/other", StringComparison.Ordinal);

            File.WriteAllText(Path.Combine(harness.RepositoryFolder, "commitfence.json"), ReviewSources.Settings(withMessage));

            var outcome = harness.RunWithInput(_promptHookArguments, input);

            Assert.Equal(ExitCode.Blocked, outcome.ExitCode);
            Assert.Contains("2 of 2", outcome.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("3 of 3", outcome.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("Braces are not allowed", outcome.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Empty stdin passes when local tips match remote tips and marks the review incomplete when unpublished commits exist.
    /// </summary>
    /// <param name="scenario">The local-vs-remote tip scenario under test.</param>
    [Theory]
    [InlineData("KnownUpToDate")]
    [InlineData("UnpublishedLocalCommits")]
    public void EmptyHookInputDependsOnUnpublishedWork(string scenario)
    {
        using(var harness = new ReviewHarness())
        {
            harness.Fake.AddCommit("published", new Dictionary<string, string>(StringComparer.Ordinal) { ["README.md"] = "text\n" });
            harness.Fake.AddCommit("local", new Dictionary<string, string>(StringComparer.Ordinal) { ["README.md"] = "more text\n" }, "published");
            harness.Fake.RemoteTips.Add(FakeGit.IdOf("published"));
            harness.Fake.LocalTips.Add(FakeGit.IdOf(string.CompareOrdinal(scenario, "KnownUpToDate") == 0 ? "published" : "local"));

            var outcome = harness.RunWithInput(_hookArguments, string.Empty);

            if(string.CompareOrdinal(scenario, "KnownUpToDate") == 0)
            {
                Assert.Equal(ExitCode.Passed, outcome.ExitCode);
                Assert.Empty(harness.Fake.Diffs);
                return;
            }

            Assert.Equal(ExitCode.Incomplete, outcome.ExitCode);
            Assert.Contains("no ref lines", outcome.Text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A range changing only <c>commitfence.json</c> validates the settings file in the working folder without invoking a
    /// build toolchain.
    /// </summary>
    /// <param name="scenario">The settings-only change scenario under test.</param>
    [Theory]
    [InlineData("Malformed")]
    [InlineData("EnablesBuildDependentRule")]
    public void SettingsOnlyChangeIsValidatedWithoutBuilding(string scenario)
    {
        var toolchain = new FakeToolchain();
        var source = ReviewSources.Class("Core", ReviewSources.Add);
        var isMalformed = string.CompareOrdinal(scenario, "Malformed") == 0;
        var newSettings = isMalformed ? "{ \"rules\": [ \n" : ReviewSources.Settings(ReviewSources.Team011);

        using(var harness = new ReviewHarness())
        {
            harness.Languages = new List<ILanguage> { new TestLanguage(toolchain) };
            harness.Fake.AddCommit("old", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010), ["src/Core.cs"] = source });
            harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = newSettings, ["src/Core.cs"] = source }, "old");
            harness.WriteCommitToWorkFolder("new");

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Empty(toolchain.Requests);
            if(isMalformed)
            {
                Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
                Assert.Contains("commitfence.json", outcome.Text, StringComparison.Ordinal);
                Assert.Contains("commitfence.json (in the working folder)", outcome.Text, StringComparison.Ordinal);
                return;
            }

            Assert.Equal(ExitCode.Passed, outcome.ExitCode);
            Assert.Contains("Rule files changed: commitfence.json", outcome.Text, StringComparison.Ordinal);
        }
    }

    private void RememberLockAsked(int count)
    {
        _locksAsked = count;
    }

    private static CommandOutcome RunQuickReview(ReviewHarness harness, string form)
    {
        if(string.CompareOrdinal(form, "--hook") == 0)
            return harness.Run("review", form, "pre-commit", "--quick");

        if(string.CompareOrdinal(form, "--files") == 0)
            return harness.Run("review", form, "Example.cs", "--quick");

        return harness.Run("review", form, "--quick");
    }

    private static string AfterSourceForChange(string change, string before)
    {
        if(string.CompareOrdinal(change, "breach") == 0)
            return ReviewSources.Class("Core", ReviewSources.Add, ReviewSources.SignBad);

        if(string.CompareOrdinal(change, "clean") == 0)
            return ReviewSources.Class("Core", ReviewSources.Add, ReviewSources.Twice);

        return before;
    }

    private static string PushLine(string localCommit, string remoteCommit)
    {
        return $"refs/heads/main {FakeGit.IdOf(localCommit)} refs/heads/main {FakeGit.IdOf(remoteCommit)}\n";
    }
}