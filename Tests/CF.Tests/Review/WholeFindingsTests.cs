using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// What a whole review of a folder reports: only findings in the files it selected, a build failure wherever it lies, a
/// file no project compiles, a prerequisite that does not build, and the settings it was told to use.
/// </summary>
public sealed class WholeFindingsTests
{
    private static string Structure { get; } = """
        "structure": {
            "modules": { "high": ["namespace:Demo.High"], "low": ["namespace:Demo.Low"] },
            "directions": { "allow": ["high -> low"] }
        }
        """;

    /// <summary>
    /// The reach filter keeps compiler and project diagnostics outside the changed file scope while dropping out-of-scope rule findings.
    /// </summary>
    [Fact]
    public void ReachFilterPreservesBuildFailuresOutsideSourceScope()
    {
        var changed = new List<ChangedFile> { new ChangedFile
        {
            Path = "src/In.cs",
            Language = "csharp",
            Status = ChangeStatus.Added,
            ChangedLines = new List<LineRange> { LineRange.ForWholeFile() }
        } };
        var linkedCompileError = new Finding
        {
            RuleId = "CS0117",
            Source = FindingSource.Compiler,
            Severity = Severity.Block,
            Language = "csharp",
            Project = "App",
            TargetFramework = "net11.0",
            File = "shared/Linked.cs",
            Line = 3,
            Column = 5,
            Message = "a member is missing"
        };
        var oldRuleBreach = new Finding
        {
            RuleId = "TEAM010",
            Source = FindingSource.CodeRule,
            Severity = Severity.Block,
            Language = "csharp",
            Project = "App",
            TargetFramework = "net11.0",
            File = "shared/Linked.cs",
            Line = 7,
            Column = 1,
            Message = "braces"
        };
        var projectDiagnostic = new Finding
        {
            RuleId = "MSB3277",
            Source = FindingSource.Compiler,
            Severity = Severity.Warn,
            Language = "csharp",
            Project = "App",
            TargetFramework = "net11.0",
            Message = "a version conflict"
        };

        var kept = ReachFilter.Keep(new Finding[] { linkedCompileError, oldRuleBreach, projectDiagnostic }, changed);

        Assert.Equal(new Finding[] { linkedCompileError, projectDiagnostic }, kept);
    }

    /// <summary>
    /// A whole-folder review reports findings and rule counts only for files inside the selected folder.
    /// </summary>
    [Fact]
    public void WholeReviewReportsOnlyFindingsInSelectedFiles()
    {
        var helper = ReviewSources.Class("Helper", ReviewSources.SignBad);
        var other = ReviewSources.Class("Other", ReviewSources.SignBad);

        using(var harness = new ReviewHarness())
        {
            var settings = "{ \"rules\": [" + ReviewSources.Team010 + "], " + Structure + " }\n";

            harness.Fake.AddCommit("head", new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["commitfence.json"] = settings,
                ["src/App/Util/Helper.cs"] = helper,
                ["src/App/Other.cs"] = other,
                ["src/Clean/Fine.cs"] = ReviewSources.Class("Fine", ReviewSources.SignOk)
            });
            harness.Fake.Name("HEAD", "head");
            var answers = CreateAnswers("src/App/Util/Helper.cs", "src/App/Other.cs");
            var toolchainAnswer = new FixedToolchainAnswer(CreateAnalyzerFindings("src/App/Util/Helper.cs", "src/App/Other.cs"), answers);
            var toolchain = new FakeToolchain { Answer = toolchainAnswer.Answer };

            harness.Languages = new List<ILanguage> { new TestLanguage(toolchain, new FakeMeaningSource(answers)) };

            var nested = Review(harness, "src/App/Util");
            var repository = Review(harness, string.Empty);
            var clean = Review(harness, "src/Clean");

            Assert.Equal(Expected("src/App/Util/Helper.cs", helper), SummariesOf(nested));
            Assert.Equal(ExitCode.Blocked, nested.ExitCode);
            Assert.Equal(new RuleCount[] { new RuleCount("ARCH001", 1), new RuleCount("IDE0044", 1), new RuleCount("TEAM010", 1) }, nested.CountByRule());

            var expectedRepository = new List<ExpectedFindingSummary>();

            expectedRepository.AddRange(Expected("src/App/Other.cs", other));
            expectedRepository.AddRange(Expected("src/App/Util/Helper.cs", helper));

            Assert.Equal(expectedRepository, SummariesOf(repository));
            Assert.Equal(new RuleCount[] { new RuleCount("ARCH001", 2), new RuleCount("IDE0044", 2), new RuleCount("TEAM010", 2) }, repository.CountByRule());

            Assert.Empty(clean.Findings);
            Assert.Equal(ExitCode.Passed, clean.ExitCode);
        }
    }

    /// <summary>
    /// A C# file outside any project still blocks on syntax rules while recording a coverage gap without invoking dotnet.
    /// </summary>
    [Fact]
    public void LooseFileCanBlockAnIncompleteReview()
    {
        var loose = ReviewSources.Class("Loose", ReviewSources.SignBad);
        var runner = new ScriptedProcessRunner();

        using(var harness = new ReviewHarness())
        {
            harness.Languages = new List<ILanguage> { new CSharpLanguage(runner, new SystemFileSystem(), new FolderOfTest(Path.Combine(harness.Scratch, "data"))) };
            harness.Fake.AddCommit("head", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010), ["Loose.cs"] = loose });
            harness.Fake.Name("HEAD", "head");

            var result = Review(harness, string.Empty);

            Assert.Equal(ExitCode.Blocked, result.ExitCode);

            var finding = Assert.Single(result.Findings);

            Assert.Equal("Loose.cs", finding.File);
            Assert.Equal("TEAM010", finding.RuleId);
            Assert.Equal(ReviewSources.LineOf(loose, "if(x > 0)"), finding.Line);

            var gap = ReviewResults.SingleFailedCoverage(result.Coverage);

            Assert.Equal("Loose.cs", gap.What);
            Assert.Contains("no project compiles this file", gap.Reason, StringComparison.Ordinal);
            Assert.Empty(runner.Requests);
        }
    }

    /// <summary>
    /// An unreadable project or failing prerequisite leaves the selected project review incomplete without reporting prerequisite findings.
    /// </summary>
    /// <param name="selectedProjectCannotBeRead">True to simulate evaluation failure on the selected project; false to fail building its prerequisite.</param>
    [Theory]
    [InlineData(false, TestDisplayName = "a prerequisite of the selected project does not build")]
    [InlineData(true, TestDisplayName = "the selected project cannot be read")]
    public void FailedPrerequisiteMakesSelectedProjectIncomplete(bool selectedProjectCannotBeRead)
    {
        var runner = ScriptedDotnet.Create(selectedProjectCannotBeRead);

        using(var harness = new ReviewHarness())
        {
            harness.Languages = new List<ILanguage> { new CSharpLanguage(runner, new SystemFileSystem(), new FolderOfTest(Path.Combine(harness.Scratch, "data"))) };
            harness.Fake.AddCommit("head", new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010),
                ["App/App.csproj"] = ReviewSources.ProjectFile,
                ["App/Program.cs"] = ReviewSources.Class("Program", ReviewSources.Add),
                ["Lib/Lib.csproj"] = ReviewSources.ProjectFile,
                ["Lib/Lib.cs"] = ReviewSources.Class("Lib", ReviewSources.SignBad)
            });
            harness.Fake.Name("HEAD", "head");

            var result = Review(harness, "App");

            Assert.Equal(ExitCode.Incomplete, result.ExitCode);
            Assert.False(HasBlockingFinding(result.Findings));
            Assert.False(HasFindingInFolder(result.Findings, "Lib/"));

            var builds = BuildRequests(runner.Requests);

            if(selectedProjectCannotBeRead)
            {
                Assert.Empty(builds);
                Assert.True(HasExactFailedCoverage(result.Coverage, "App", "cannot evaluate"));
                return;
            }

            Assert.EndsWith("Lib.csproj", Assert.Single(builds).Arguments[1], StringComparison.Ordinal);
            Assert.True(HasPrefixFailedCoverage(result.Coverage, "Lib", "does not build"));
            Assert.True(HasPrefixFailedCoverage(result.Coverage, "App", "prerequisite Lib"));
        }
    }

    /// <summary>
    /// A whole review uses the explicit <c>--settings</c> file when given and reports invalid external or committed settings without running toolchains.
    /// </summary>
    [Fact]
    public void WholeReviewUsesTheRequestedSettingsSource()
    {
        var source = ReviewSources.Class("Core", ReviewSources.SignBad, "public int Run()\n{\n    return 1;\n}");
        var committed = ReviewSources.Settings(ReviewSources.Team010);

        using(var harness = new ReviewHarness())
        {
            var external = Path.Combine(harness.Scratch, "external.json");

            File.WriteAllText(external, ReviewSources.Settings(ReviewSources.NoRun));
            AddHead(harness, committed, source);

            var outcome = harness.Run("review", "--all", "--settings", external);

            Assert.Equal(ExitCode.Blocked, outcome.ExitCode);
            Assert.Contains("error EXT010", outcome.Text, StringComparison.Ordinal);
            Assert.DoesNotContain("TEAM010", outcome.Text, StringComparison.Ordinal);
        }

        using(var harness = new ReviewHarness())
        {
            var toolchain = new FakeToolchain();

            harness.Languages = new List<ILanguage> { new TestLanguage(toolchain) };
            var external = Path.Combine(harness.Scratch, "broken.json");

            File.WriteAllText(external, "{ \"rules\": [ \n");
            AddHead(harness, committed, source);

            var outcome = harness.Run("review", "--all", "--settings", external);

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains(external, outcome.Text, StringComparison.Ordinal);
            Assert.Empty(toolchain.Requests);
        }

        using(var harness = new ReviewHarness())
        {
            var toolchain = new FakeToolchain();

            harness.Languages = new List<ILanguage> { new TestLanguage(toolchain) };
            AddHead(harness, "{ \"rules\": [ \n", source);

            var outcome = harness.Run("review", "--all");

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains("commitfence.json (in the tree under review)", outcome.Text, StringComparison.Ordinal);
            Assert.Empty(toolchain.Requests);
        }
    }

    private static bool HasBlockingFinding(IReadOnlyList<Finding> findings)
    {
        foreach(var finding in findings)
        {
            if(finding.Severity == Severity.Block)
                return true;
        }

        return false;
    }

    private static bool HasFindingInFolder(IReadOnlyList<Finding> findings, string prefix)
    {
        foreach(var finding in findings)
        {
            if(finding.File != null && finding.File.StartsWith(prefix, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static List<ProcessRequest> BuildRequests(IReadOnlyList<ProcessRequest> requests)
    {
        var matcher = new RequestWithArgument("-t:Build");
        var builds = new List<ProcessRequest>();

        foreach(var request in requests)
        {
            if(matcher.Matches(request))
                builds.Add(request);
        }

        return builds;
    }

    private static bool HasExactFailedCoverage(IReadOnlyList<Coverage> coverage, string what, string reasonSubstring)
    {
        foreach(var entry in coverage)
        {
            if(string.CompareOrdinal(entry.What, what) == 0 && entry.Status == CoverageStatus.Failed && entry.Reason.Contains(reasonSubstring, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool HasPrefixFailedCoverage(IReadOnlyList<Coverage> coverage, string whatPrefix, string reasonSubstring)
    {
        foreach(var entry in coverage)
        {
            if(entry.What.StartsWith(whatPrefix, StringComparison.Ordinal) && entry.Status == CoverageStatus.Failed && entry.Reason.Contains(reasonSubstring, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static void AddHead(ReviewHarness harness, string settings, string source)
    {
        harness.Fake.AddCommit("head", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/Core.cs"] = source });
        harness.Fake.Name("HEAD", "head");
    }

    private static ReviewResult Review(ReviewHarness harness, string target)
    {
        var path = target.Length == 0 ? string.Empty : Path.Combine(harness.RepositoryFolder, target);

        return harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForWholeFolder(path), null);
    }

    private static List<ExpectedFindingSummary> SummariesOf(ReviewResult result)
    {
        var summaries = new List<ExpectedFindingSummary>(result.Findings.Count);

        foreach(var finding in result.Findings)
        {
            summaries.Add(new ExpectedFindingSummary(finding.File, finding.Line, finding.RuleId, finding.Severity));
        }

        StableSort.Sort(summaries, CompareFindingSummaries);
        return summaries;
    }

    /// <summary>
    /// What the review has for one file: the syntax rule at its line, the warning of the build at line 3, and the layer
    /// direction at line 8.
    /// </summary>
    private static List<ExpectedFindingSummary> Expected(string file, string source)
    {
        var expected = new List<ExpectedFindingSummary>
        {
            new ExpectedFindingSummary(file, 3, "IDE0044", Severity.Warn),
            new ExpectedFindingSummary(file, 8, "ARCH001", Severity.Block),
            new ExpectedFindingSummary(file, ReviewSources.LineOf(source, "if(x > 0)"), "TEAM010", Severity.Block)
        };

        StableSort.Sort(expected, CompareFindingSummaries);
        return expected;
    }

    private static int CompareFindingSummaries(ExpectedFindingSummary left, ExpectedFindingSummary right)
    {
        var byFile = string.CompareOrdinal(left.File, right.File);

        if(byFile != 0)
            return byFile;

        var byLine = Nullable.Compare(left.Line, right.Line);

        if(byLine != 0)
            return byLine;

        return string.CompareOrdinal(left.RuleId, right.RuleId);
    }

    private static List<Finding> CreateAnalyzerFindings(params string[] files)
    {
        var findings = new List<Finding>(files.Length);

        foreach(var file in files)
        {
            findings.Add(new Finding
            {
                RuleId = "IDE0044",
                Source = FindingSource.EditorConfig,
                Severity = Severity.Warn,
                Language = "csharp",
                Project = "Demo",
                TargetFramework = "net11.0",
                File = file,
                Line = 3,
                Column = 1,
                Message = "make it readonly",
                Reach = ArtifactReach.OfSpan(new SourceSpan(3, 1, 3, 10))
            });
        }

        return findings;
    }

    private static MeaningAnswers CreateAnswers(params string[] files)
    {
        var uses = new List<MeaningUse>(files.Length);

        foreach(var file in files)
        {
            uses.Add(new MeaningUse
            {
                File = file,
                Member = "Sign",
                MemberNamespace = "Demo.Low",
                MemberAssembly = "Demo",
                Used = "Demo.High.Thing.Do",
                UsedType = "Demo.High.Thing",
                UsedNamespace = "Demo.High",
                UsedAssembly = "Demo",
                UsedFile = "src/High/Thing.cs",
                Places = new List<SourcePoint> { new SourcePoint(8, 13) }
            });
        }

        return new MeaningAnswers
        {
            Language = "csharp",
            Declarations = new List<MeaningDeclaration>(),
            Uses = uses,
            Parts = new List<string>(),
            Gaps = new List<string>(),
            FailedBuilds = new List<string>(),
            TreeAssemblies = new List<string>()
        };
    }
}