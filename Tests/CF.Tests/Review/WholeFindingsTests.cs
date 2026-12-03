using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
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
    /// A whole-folder review judges the files where they lie in the working folder, with the analysis library and no build: it
    /// reports findings and rule counts only for files inside the selected folder, and names what it left out.
    /// </summary>
    [Fact]
    public void WholeReviewReportsOnlyFindingsInSelectedFiles()
    {
        var helper = ReviewSources.Class("Helper", ReviewSources.SignBad);
        var other = ReviewSources.Class("Other", ReviewSources.SignBad);

        using(var harness = new ReviewHarness())
        {
            var settings = "{ \"rules\": [" + ReviewSources.Team010 + "], " + Structure + " }\n";
            var toolchain = new FakeToolchain();

            CommitHead(harness, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["commitfence.json"] = settings,
                ["src/App/Util/Helper.cs"] = helper,
                ["src/App/Other.cs"] = other,
                ["src/Clean/Fine.cs"] = ReviewSources.Class("Fine", ReviewSources.SignOk)
            });
            harness.Languages = new List<ILanguage> { new TestLanguage(toolchain) };
            harness.Analyses = new List<ICodeAnalysis> { new CSharpCodeAnalysis() };

            var nested = Review(harness, "src/App/Util");
            var repository = Review(harness, string.Empty);
            var clean = Review(harness, "src/Clean");

            Assert.Equal(Expected("src/App/Util/Helper.cs", helper), SummariesOf(nested));
            Assert.Equal(ExitCode.Blocked, nested.ExitCode);
            Assert.Equal(new RuleCount[] { new RuleCount("TEAM010", 1) }, nested.CountByRule());

            var expectedRepository = new List<ExpectedFindingSummary>();

            expectedRepository.AddRange(Expected("src/App/Other.cs", other));
            expectedRepository.AddRange(Expected("src/App/Util/Helper.cs", helper));

            Assert.Equal(expectedRepository, SummariesOf(repository));
            Assert.Equal(new RuleCount[] { new RuleCount("TEAM010", 2) }, repository.CountByRule());

            Assert.Empty(clean.Findings);
            Assert.Equal(ExitCode.Passed, clean.ExitCode);
        }
    }

    /// <summary>
    /// A C# file outside any project is judged like any other: a whole-folder review needs no project, so it blocks on the
    /// file's own findings, records no coverage gap and starts no dotnet.
    /// </summary>
    [Fact]
    public void LooseFileIsJudgedWithNoProjectAndNoGap()
    {
        var loose = ReviewSources.Class("Loose", ReviewSources.SignBad);
        var runner = new ScriptedProcessRunner();

        using(var harness = new ReviewHarness())
        {
            harness.Languages = new List<ILanguage> { new CSharpLanguage(runner, new SystemFileSystem()) };
            harness.Analyses = new List<ICodeAnalysis> { new CSharpCodeAnalysis() };
            CommitHead(harness, new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010), ["Loose.cs"] = loose });

            var result = Review(harness, string.Empty);

            Assert.Equal(ExitCode.Blocked, result.ExitCode);

            var finding = Assert.Single(result.Findings);

            Assert.Equal("Loose.cs", finding.File);
            Assert.Equal("TEAM010", finding.RuleId);
            Assert.Equal(ReviewSources.LineOf(loose, "if(x > 0)"), finding.Line);

            foreach(var entry in result.Coverage)
            {
                Assert.Equal(CoverageStatus.Reviewed, entry.Status);
            }

            Assert.Empty(runner.Requests);
        }
    }

    /// <summary>
    /// A whole-folder review makes no build, so a project that cannot be read or whose prerequisite does not build changes
    /// nothing: the files are judged, no process is started and the review names the build as left out.
    /// </summary>
    /// <param name="selectedProjectCannotBeRead">True when the scripted dotnet would fail to evaluate the selected project; false when it would fail to build its prerequisite.</param>
    [Theory]
    [InlineData(false, TestDisplayName = "a prerequisite of the selected project does not build")]
    [InlineData(true, TestDisplayName = "the selected project cannot be read")]
    public void NoBuildIsMadeSoNoProjectCanFailIt(bool selectedProjectCannotBeRead)
    {
        var runner = ScriptedDotnet.Create(selectedProjectCannotBeRead);

        using(var harness = new ReviewHarness())
        {
            harness.Languages = new List<ILanguage> { new CSharpLanguage(runner, new SystemFileSystem()) };
            harness.Analyses = new List<ICodeAnalysis> { new CSharpCodeAnalysis() };
            CommitHead(harness, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010),
                ["App/App.csproj"] = ReviewSources.ProjectFile,
                ["App/Program.cs"] = ReviewSources.Class("Program", ReviewSources.Add),
                ["Lib/Lib.csproj"] = ReviewSources.ProjectFile,
                ["Lib/Lib.cs"] = ReviewSources.Class("Lib", ReviewSources.SignBad)
            });

            var result = Review(harness, "App");

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Empty(result.Findings);
            Assert.Empty(runner.Requests);

            foreach(var entry in result.Coverage)
            {
                Assert.Equal(CoverageStatus.Reviewed, entry.Status);
                Assert.StartsWith("App/", entry.What, StringComparison.Ordinal);
            }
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

            harness.Analyses = new List<ICodeAnalysis> { new CSharpCodeAnalysis() };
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
        }

        using(var harness = new ReviewHarness())
        {
            var toolchain = new FakeToolchain();

            harness.Languages = new List<ILanguage> { new TestLanguage(toolchain) };
            AddHead(harness, "{ \"rules\": [ \n", source);

            var outcome = harness.Run("review", "--all");

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains("commitfence.json (in the working folder)", outcome.Text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A whole review learns from the analysis's own answer which files the reading of the whole folder took in: a listed file
    /// the analysis says it did not read is judged on its own, its finding is reported, and the review says so.
    /// </summary>
    [Fact]
    public void AListedFileTheAnalysisDidNotReadIsJudgedOnItsOwn()
    {
        var read = ReviewSources.Class("A", ReviewSources.SignBad);
        var notRead = ReviewSources.Class("B", ReviewSources.SignBad);

        using(var harness = new ReviewHarness())
        {
            var analysis = new OneFileReadAnalysis(new CSharpCodeAnalysis(), Path.Combine(harness.RepositoryFolder, "src", "A.cs"));

            harness.Analyses = new List<ICodeAnalysis> { analysis };
            CommitHead(harness, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["commitfence.json"] = ReviewSources.Settings(ReviewSources.Team010),
                ["src/A.cs"] = read,
                ["src/B.cs"] = notRead
            });

            var result = Review(harness, string.Empty);

            var expected = new List<ExpectedFindingSummary>();

            expected.AddRange(Expected("src/A.cs", read));
            expected.AddRange(Expected("src/B.cs", notRead));

            Assert.Equal(ExitCode.Blocked, result.ExitCode);
            Assert.Equal(expected, SummariesOf(result));
            Assert.Contains("src/B.cs is not among the files the reading of the whole folder takes in, so it was judged on its own", result.Summary, StringComparison.Ordinal);
            Assert.DoesNotContain("src/A.cs is not among", result.Summary, StringComparison.Ordinal);

            foreach(var entry in result.Coverage)
            {
                Assert.Equal(CoverageStatus.Reviewed, entry.Status);
            }
        }
    }

    private static void AddHead(ReviewHarness harness, string settings, string source)
    {
        CommitHead(harness, new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["src/Core.cs"] = source });
    }

    /// <summary>
    /// The last commit lists the files, and the working folder holds them: a whole review reads them where they lie.
    /// </summary>
    private static void CommitHead(ReviewHarness harness, Dictionary<string, string> files)
    {
        harness.Fake.AddCommit("head", files);
        harness.Fake.Name("HEAD", "head");

        foreach(var file in files)
        {
            var path = Path.Combine(harness.RepositoryFolder, file.Key);

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, file.Value);
        }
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
    /// What the review has for one file: the syntax rule at its line. The warning of the build and the layer direction are
    /// left out by a review that makes no build.
    /// </summary>
    private static List<ExpectedFindingSummary> Expected(string file, string source)
    {
        return new List<ExpectedFindingSummary>
        {
            new ExpectedFindingSummary(file, ReviewSources.LineOf(source, "if(x > 0)"), "TEAM010", Severity.Block)
        };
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
}