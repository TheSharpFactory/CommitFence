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
    /// A recorded structure judgment persists across file reviews and incomplete runs, and clears only on a passing review.
    /// </summary>
    /// <param name="wholeFolder">Whether to run a whole-folder review, which makes no build and judges no structure, rather than a commit range review.</param>
    /// <param name="failWrite">Whether persisting the judgment fails because the target directory is a file.</param>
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

            TreeFiles.Write(harness.RepositoryFolder, "commitfence.json", Settings);
            TreeFiles.Write(harness.RepositoryFolder, FilePath, source);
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
            var review = harness.Service().ReviewChanges(harness.RepositoryFolder, scope, null);

            if(wholeFolder)
            {
                // a folder on command makes no build, so it judges no structure: it names the rule as left out and records nothing
                Assert.Equal(ExitCode.Passed, review.ExitCode);
                Assert.Empty(review.Findings);
                Assert.Contains(ReviewSources.FolderReviewLeftOut, review.Skipped);
                Assert.Null(service.Show(harness.RepositoryFolder).LastJudgment);
                return;
            }

            if(string.CompareOrdinal(originalPath, "src/App/Original.cs") == 0)
            {
                Assert.Equal(ExitCode.Passed, review.ExitCode);
                Assert.Empty(review.Findings);
                Assert.Empty(Assert.IsType<StructureJudgment>(service.Show(harness.RepositoryFolder).LastJudgment).Breaches);
                return;
            }

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            Assert.Equal("ARCH001", Assert.Single(review.Findings).RuleId);

            var report = service.Show(harness.RepositoryFolder);

            if(failWrite)
            {
                Assert.Null(report.LastJudgment);
                return;
            }

            var recorded = Assert.IsType<StructureJudgment>(report.LastJudgment);
            var breach = Assert.Single(recorded.Breaches);
            var expected = new StructureBreach
            {
                FromModule = "app",
                ToModule = "store",
                Member = "Caller.Run",
                UsedType = "Secret",
                File = FilePath,
                Line = 4
            };

            Assert.Equal(new DateTimeOffset(2026, 11, 24, 12, 0, 0, TimeSpan.Zero), recorded.EndedAt);
            Assert.Null(recorded.Folder);
            Assert.Equal(expected, breach);
            Assert.Equal("app may not use store. Caller.Run uses Secret, in src/App/Caller.cs, line 4.", breach.Sentence);
            Assert.Equal("1 use breaks a direction", report.JudgmentSentence(recorded.EndedAt));
            var originalFile = Assert.Single(Directory.GetFiles(data.RootFolder, "*.json", SearchOption.AllDirectories));
            var original = File.ReadAllText(originalFile);

            harness.Service().ReviewFiles(Path.Combine(harness.RepositoryFolder, "commitfence.json"),
                new List<FileToReview> { new FileToReview(FilePath, Path.Combine(harness.RepositoryFolder, FilePath)) });
            Assert.Equal(original, File.ReadAllText(originalFile));
            toolchain.Answer = IncompleteMeaningAnswer;
            var incomplete = harness.Service().ReviewChanges(harness.RepositoryFolder, scope, null);

            Assert.Equal(ExitCode.Incomplete, incomplete.ExitCode);
            Assert.Equal(original, File.ReadAllText(originalFile));

            toolchain.Answer = NothingAnswer;
            var clean = harness.Service().ReviewChanges(harness.RepositoryFolder, scope, null);

            Assert.Equal(ExitCode.Passed, clean.ExitCode);
            var cleanReport = service.Show(harness.RepositoryFolder);

            Assert.Empty(Assert.IsType<StructureJudgment>(cleanReport.LastJudgment).Breaches);
            Assert.Equal("Nothing breaks them in the last review of the changes, today 12:00", cleanReport.JudgmentSentence(recorded.EndedAt));
        }
    }

    private static ToolchainResult IncompleteMeaningAnswer(ToolchainRequest request)
    {
        return new ToolchainResult
        {
            Findings = Array.Empty<Core.Findings.Finding>(),
            Coverage = Array.Empty<Core.Findings.Coverage>(),
            Notes = Array.Empty<string>(),
            Meaning = MeaningAnswers.Missing("csharp", "Incomplete build"),
            Readings = Array.Empty<FileReading>()
        };
    }

    private static ToolchainResult NothingAnswer(ToolchainRequest request)
    {
        return FakeToolchain.Nothing();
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