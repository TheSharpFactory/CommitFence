using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Services;
using CF.Tests.Review.Support;
using CF.Tests.Toolchain.Support;
using Xunit;
using ReviewHarness = CF.Tests.Review.Support.ReviewHarness;

namespace CF.Tests.Review;

/// <summary>The last review that judged structure, through the same review path the programs use.</summary>
public sealed class StructureJudgmentTests
{
    private static string FilePath { get; } = "src/App/Caller.cs";
    private static string Settings { get; } = /*lang=json,strict*/ """
        {
          "structure": {
            "modules": {"app":["folder:src/App/**"],"web":["folder:src/Web/**"],"store":["namespace:Demo.Store"]},
            "directions": {"allow":["store -> app"]}
          }
        }
        """;

    /// <summary>
    /// A range review makes no build, so it judges no structure: it finds no layer breach, names the rule as left out, and
    /// neither refreshes nor clears a judgment an earlier review recorded, whatever it ends in (it passes, it is incomplete,
    /// the file is renamed, the judgments cannot be written). A whole-folder review makes no build either and records nothing.
    /// </summary>
    /// <param name="wholeFolder">Whether to run a whole-folder review rather than a commit range review.</param>
    /// <param name="failWrite">Whether persisting a judgment would fail because the target directory is a file.</param>
    /// <param name="originalPath">The pre-rename source path, or null when the file was not renamed.</param>
    [Theory]
    [InlineData(false, false, null)]
    [InlineData(false, true, null)]
    [InlineData(true, false, null)]
    [InlineData(false, false, "src/App/Original.cs")]
    [InlineData(false, false, "src/Web/Original.cs")]
    public void CompletedJudgmentSurvivesOtherReviews(bool wholeFolder, bool failWrite, string originalPath)
    {
        using(var harness = new ReviewHarness())
        {
            var files = new SystemFileSystem();
            var data = new TestDataFolder(Path.Combine(harness.Scratch, "judgments"));

            if(failWrite)
                File.WriteAllText(data.RootFolder, "A directory cannot be made here.");

            var judgments = new FileStructureJudgments(data, files);

            harness.StructureJudgments = judgments;
            var before = originalPath == null ? FakeToolchain.CompleteAnswers() : Answers(originalPath);
            var after = Answers(FilePath);
            var toolchainAnswer = new FixedToolchainAnswer(Array.Empty<Core.Findings.Finding>(), after);
            var toolchain = new FakeToolchain { Answer = toolchainAnswer.Answer };

            harness.Languages = new List<ILanguage> { new TestLanguage(toolchain, new FakeMeaningSource(before)) };
            var source = "namespace Demo.App;\n\nclass Caller { }\n";

            harness.Fake.AddCommit("before", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = Settings, [originalPath != null ? originalPath : FilePath] = source });
            harness.Fake.AddCommit("after", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = Settings, [FilePath] = source + "\n" }, "before");
            harness.Fake.Name("HEAD", "after");
            if(originalPath != null)
                harness.Fake.DiffAnswer = new FixedDiffAnswer($"diff --git a/{originalPath} b/{FilePath}\nsimilarity index 100%\nrename from {originalPath}\nrename to {FilePath}\n").Answer;

            harness.WriteCommitToWorkFolder("after");
            var service = new StructureService(new StructureServiceParts
            {
                Files = files,
                SettingsLock = new FileSettingsLock(data),
                Languages = harness.Languages,
                Git = harness.Git,
                Judgments = judgments
            });

            Assert.Null(service.Show(harness.RepositoryFolder).LastJudgment);

            var scope = wholeFolder ? ReviewScope.ForWholeFolder(Path.Combine(harness.RepositoryFolder, "src", "App")) : ReviewScope.ForRange("before", "after");

            if(!wholeFolder && !failWrite)
                judgments.Save(harness.Fake.Repository, EarlierJudgment());

            var original = failWrite || wholeFolder ? null : File.ReadAllText(Assert.Single(Directory.GetFiles(data.RootFolder, "*.json", SearchOption.AllDirectories)));
            var review = harness.Service().ReviewChanges(harness.RepositoryFolder, scope, null);

            Assert.Equal(ExitCode.Passed, review.ExitCode);
            Assert.Empty(review.Findings);
            Assert.Empty(toolchain.Requests);

            if(wholeFolder)
            {
                // a folder on command makes no build, so it judges no structure: it names the rule as left out and records nothing
                Assert.Contains(ReviewSources.FolderReviewLeftOut, review.Skipped);
                Assert.Null(service.Show(harness.RepositoryFolder).LastJudgment);
                return;
            }

            Assert.Contains(ReviewSources.ChangeReviewLeftOut, review.Skipped);

            if(failWrite)
            {
                Assert.Null(service.Show(harness.RepositoryFolder).LastJudgment);
                return;
            }

            AssertEarlierJudgmentKept(service.Show(harness.RepositoryFolder), data.RootFolder, original);

            harness.Service().ReviewFiles(Path.Combine(harness.RepositoryFolder, "commitfence.json"),
                new List<FileToReview> { new FileToReview(FilePath, Path.Combine(harness.RepositoryFolder, FilePath)) });
            AssertEarlierJudgmentKept(service.Show(harness.RepositoryFolder), data.RootFolder, original);

            // a range whose head is not a revision of the repository is an incomplete review
            var incomplete = harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("before", "missing"), null);

            Assert.Equal(ExitCode.Incomplete, incomplete.ExitCode);
            AssertEarlierJudgmentKept(service.Show(harness.RepositoryFolder), data.RootFolder, original);

            var clean = harness.Service().ReviewChanges(harness.RepositoryFolder, scope, null);

            Assert.Equal(ExitCode.Passed, clean.ExitCode);
            AssertEarlierJudgmentKept(service.Show(harness.RepositoryFolder), data.RootFolder, original);
        }
    }

    /// <summary>
    /// A push review makes no build either: it judges no structure, names the rule as left out, and neither refreshes nor
    /// clears the judgment an earlier review recorded.
    /// </summary>
    [Fact]
    public void APushReviewLeavesTheJudgmentOfAnEarlierReviewAsItWas()
    {
        using(var harness = new ReviewHarness())
        {
            var files = new SystemFileSystem();
            var data = new TestDataFolder(Path.Combine(harness.Scratch, "judgments"));
            var judgments = new FileStructureJudgments(data, files);
            var toolchain = new FakeToolchain { Answer = new FixedToolchainAnswer(Array.Empty<Core.Findings.Finding>(), Answers(FilePath)).Answer };
            var source = "namespace Demo.App;\n\nclass Caller { }\n";

            harness.StructureJudgments = judgments;
            harness.Languages = new List<ILanguage> { new TestLanguage(toolchain, new FakeMeaningSource(Answers(FilePath))) };
            harness.Fake.AddCommit("before", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = Settings, [FilePath] = source });
            harness.Fake.AddCommit("after", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = Settings, [FilePath] = source + "\n" }, "before");
            harness.WriteCommitToWorkFolder("after");
            judgments.Save(harness.Fake.Repository, EarlierJudgment());

            var original = File.ReadAllText(Assert.Single(Directory.GetFiles(data.RootFolder, "*.json", SearchOption.AllDirectories)));
            var pushed = new PushedRef("refs/heads/main", FakeGit.IdOf("after"), "refs/heads/main", FakeGit.IdOf("before"));
            var scope = ReviewScope.ForPush("origin", "https://example.invalid/origin", PushedRefs.FromRefs(new PushedRef[] { pushed }));

            var review = harness.Service().ReviewChanges(harness.RepositoryFolder, scope, null);
            var service = new StructureService(new StructureServiceParts
            {
                Files = files,
                SettingsLock = new FileSettingsLock(data),
                Languages = harness.Languages,
                Git = harness.Git,
                Judgments = judgments
            });

            Assert.Equal(ExitCode.Passed, review.ExitCode);
            Assert.Empty(review.Findings);
            Assert.Empty(toolchain.Requests);
            Assert.Contains(ReviewSources.ChangeReviewLeftOut, review.Skipped);
            AssertEarlierJudgmentKept(service.Show(harness.RepositoryFolder), data.RootFolder, original);
        }
    }

    private static StructureJudgment EarlierJudgment()
    {
        var breach = new StructureBreach
        {
            FromModule = "app",
            ToModule = "store",
            Member = "Caller.Run",
            UsedType = "Secret",
            File = FilePath,
            Line = 4
        };

        return new StructureJudgment(new DateTimeOffset(2026, 11, 20, 9, 30, 0, TimeSpan.Zero), null, new List<StructureBreach> { breach });
    }

    private static void AssertEarlierJudgmentKept(StructureReport report, string dataFolder, string original)
    {
        var recorded = Assert.IsType<StructureJudgment>(report.LastJudgment);
        var breach = Assert.Single(recorded.Breaches);

        Assert.Equal(new DateTimeOffset(2026, 11, 20, 9, 30, 0, TimeSpan.Zero), recorded.EndedAt);
        Assert.Equal("app may not use store. Caller.Run uses Secret, in src/App/Caller.cs, line 4.", breach.Sentence);
        Assert.Equal(original, File.ReadAllText(Assert.Single(Directory.GetFiles(dataFolder, "*.json", SearchOption.AllDirectories))));
    }

    private static MeaningAnswers Answers(string path)
    {
        var use = new MeaningUse
        {
            File = path,
            Member = "Caller.Run",
            MemberNamespace = "Demo.App",
            MemberAssembly = "App",
            Used = "Secret.Open",
            UsedType = "Secret",
            UsedNamespace = "Demo.Store",
            UsedAssembly = "Store",
            UsedFile = "src/Store/Secret.cs",
            Places = new List<SourcePoint> { new SourcePoint(4, 5) }
        };

        return new MeaningAnswers
        {
            Language = "csharp",
            Declarations = Array.Empty<MeaningDeclaration>(),
            Uses = new List<MeaningUse> { use },
            Parts = Array.Empty<string>(),
            Gaps = Array.Empty<string>(),
            FailedBuilds = Array.Empty<string>(),
            TreeAssemblies = Array.Empty<string>()
        };
    }
}