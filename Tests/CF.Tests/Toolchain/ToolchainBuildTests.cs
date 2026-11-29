using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CF.Adapters.Machine;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Languages.CSharp;
using CF.Languages.CSharp.Meaning;
using CF.Languages.CSharp.Toolchain;
using CF.Tests.Toolchain.Support;
using Xunit;
using NamedCases = CF.Tests.Review.Support.NamedCases;
using ReviewResults = CF.Tests.Review.Support.ReviewResults;

namespace CF.Tests.Toolchain;

/// <summary>
/// What a review does with the evidence of a build, and with the lack of it: the build is played by a script, the review
/// and the plug-in are the real ones.
/// </summary>
public sealed class ToolchainBuildTests
{
    private static readonly string[] _consumerSources = new string[] { "Consumer/Use.cs", "Consumer/Common.cs" };
    private static readonly string[] _libraryReference = new string[] { "Library/Library.csproj" };
    private static readonly string[] _librarySources = new string[] { "Library/Greeter.cs" };
    private static readonly string[] _toolSources = new string[] { "Tool/Runner.cs" };
    private static readonly string[] _branchSources = new string[] { "Branch/Branch.cs" };
    private static readonly string[] _brokenSources = new string[] { "Broken/Broken.cs" };
    private static readonly string[] _skippedTool = new string[] { "Tool (net11.0)" };
    private static readonly string[] _failedBroken = new string[] { "Broken (net11.0)" };
    private static readonly string[] _unownedChanges = new string[] { "M:Library/Greeter.cs", "M:Stray/Stray.cs" };
    private static readonly string[] _unownedSources = new string[] { "Stray/Stray.cs" };
    private static readonly string[] _net9Defines = new string[] { "NET9_0", "FEATURE_X" };
    private static readonly string[] _net11Defines = new string[] { "NET11_0" };
    private static readonly int?[] _conditionalLines = new int?[] { 8, 11, 14 };
    private static readonly string[] _conditionalFrameworks = new string[] { "net9.0", "net11.0", null };
    private static readonly string[] _conditionalProjects = new string[] { "Library", "Library", null };
    private static readonly string[] _retriedFindings = new string[] { "CS0103@7", "IDE0044@12" };
    private static readonly string[] _retriedRules = new string[] { "IDE0044" };

    private static string SourceWithConditionalBreaches { get; } = """
        namespace N;

        public class C
        {
            public int A(int v)
            {
        #if NET9_0 && FEATURE_X
                if(v > 0) { return 1; }
        #endif
        #if NET11_0
                if(v > 1) { return 2; }
        #endif
        #if NET9_0 || NET11_0
                if(v > 2) { return 3; }
        #endif
        #if NEVER
                if(v > 3) { return 4; }
        #error never defined
        #endif
                return 0;
            }
        }

        """;

    private static readonly UnavailableSdkCase[] _unavailableSdks = new UnavailableSdkCase[]
    {
        new UnavailableSdkCase
        {
            Name = "dotnet cannot be started",
            ExitCode = -1,
            Error = "dotnet could not be started.",
            MustSay = "not installed",
            MustNotSay = "global.json"
        },
        new UnavailableSdkCase
        {
            Name = "no installed SDK fits global.json",
            ExitCode = 145,
            Error = "A compatible .NET SDK was not found. Requested SDK version: 9.0.320",
            MustSay = "global.json",
            MustNotSay = "not installed"
        }
    };

    /// <summary>The SDK failures and the corresponding review diagnostics.</summary>
    public static TheoryData<string> UnavailableSdks { get; } = NamedCases.Names(_unavailableSdks);

    private static readonly MissingEvidenceCase[] _missingEvidence = new MissingEvidenceCase[]
    {
        new MissingEvidenceCase
        {
            Name = "the compile does not finish",
            TimedOut = true,
            Output = string.Empty,
            MustSay = "did not finish",
            MustAlsoSay = string.Empty,
            ForeignRoot = false
        },
        new MissingEvidenceCase
        {
            Name = "a resource build fails before the compiler runs",
            TimedOut = false,
            Output = "Strings.resx(1,1): error MSB3552: Resource file Strings.resx cannot be read. [/x/Library.csproj]",
            MustSay = "before the compiler ran",
            MustAlsoSay = "Strings.resx",
            ForeignRoot = false
        },
        new MissingEvidenceCase
        {
            Name = "the compiler names a file by a path the tree does not contain, as a linked temporary folder makes it do",
            TimedOut = false,
            Output = string.Empty,
            MustSay = "not inside the private copy",
            MustAlsoSay = "CS0103",
            ForeignRoot = true
        }
    };

    /// <summary>The build evidence failures covered by the theory.</summary>
    public static TheoryData<string> MissingEvidence { get; } = NamedCases.Names(_missingEvidence);

    private static FakeProject Project(string name, string framework, string[] sources, params string[] references)
    {
        return new FakeProject(name + "/" + name + ".csproj", new FakeUnit(framework, sources, TreeFiles.ProjectReferences(references)));
    }

    private static BuildAnswer CompileError(FakeBuildFixture fixture, string file, int line)
    {
        var log = new SarifLogText().Rule("CS0103", "error", true).Result("CS0103", "error", "The name 'missing' does not exist in the current context.", new SarifResultPlace(fixture.FullPath(file), line, 5)).Closing("any", 1);

        return new BuildAnswer(1, log.ToString());
    }

    private static BuildAnswer ForeignRootError()
    {
        var foreign = Path.Combine(TestPaths.Temp, "cf-elsewhere", "Library", "Greeter.cs");
        var log = new SarifLogText().Rule("CS0103", "error", true).Result("CS0103", "error", "The name 'missing' does not exist in the current context.", new SarifResultPlace(foreign, 3, 5)).Closing("any", 1);

        return new BuildAnswer(1, log.ToString());
    }

    private static List<string> FailedBuilds(IEnumerable<Coverage> coverage)
    {
        var failed = new List<string>();

        foreach(var entry in coverage)
        {
            if(entry.Kind == CoverageKind.Build && entry.Status != CoverageStatus.Reviewed)
                failed.Add(entry.What);
        }

        StableSort.Sort(failed, string.CompareOrdinal);

        return failed;
    }

    /// <summary>A build failure stops only frameworks that depend on the failed unit.</summary>
    [Fact]
    public void BuildFailureStopsOnlyDependentFrameworks()
    {
        var consumer = new FakeProject("Consumer/Consumer.csproj", new FakeUnit("net9.0", _consumerSources, _libraryReference), new FakeUnit("net11.0", _consumerSources, _libraryReference));

        using(var fixture = new FakeBuildFixture(TreeFiles.NoRules, Project("Library", "net9.0", _librarySources), consumer, Project("Tool", "net11.0", _toolSources, "Consumer"), Project("Branch", "net11.0", _branchSources), Project("Broken", "net11.0", _brokenSources)))
        {
            // an error in a source nobody touched, which both frameworks of the consumer compile: it is one finding for both
            fixture.Dotnet.BuildAnswerFor = new ProjectBuildAnswer("Consumer", CompileError(fixture, "Consumer/Common.cs", 3)).Answer;
            var common = fixture.RunToolchain(ReviewHarness.Changed("Library/Greeter.cs"));

            var finding = Assert.Single(common.Findings);

            Assert.Equal("Consumer/Common.cs", finding.File);
            Assert.Equal("Consumer", finding.Project);
            var expectedFrameworks = new string[] { "net11.0", "net9.0" };

            Assert.Equal(expectedFrameworks, SortedFrameworks(finding.TargetFramework));
            Assert.Equal(_skippedTool, FailedBuilds(common.Coverage));

            // a failure of one framework only: its downstream unit is skipped, the other framework is reviewed
            fixture.Dotnet.BuildAnswerFor = new ProjectBuildAnswer("Consumer", CompileError(fixture, "Consumer/Use.cs", 7), "net11.0").Answer;
            var oneFramework = fixture.RunToolchain(ReviewHarness.Changed("Consumer/Use.cs"));

            Assert.Equal("net11.0", Assert.Single(oneFramework.Findings).TargetFramework);
            Assert.Equal(_skippedTool, FailedBuilds(oneFramework.Coverage));
            Assert.Equal(CoverageStatus.Reviewed, BuildCoverage.SingleNamed(oneFramework.Coverage, "Consumer (net9.0)").Status);
            Assert.Contains("prerequisite Consumer (net11.0)", BuildCoverage.SingleNamed(oneFramework.Coverage, "Tool (net11.0)").Reason, StringComparison.Ordinal);

            // a healthy branch is judged although another cannot restore its packages, and a block outweighs incomplete
            fixture.Dotnet.RestoreAnswer = RestoreExceptBroken;
            fixture.Dotnet.BuildAnswerFor = new ProjectBuildAnswer("Branch", CompileError(fixture, "Branch/Branch.cs", 3)).Answer;
            var buildsBefore = fixture.Dotnet.Builds.Count;
            var review = fixture.Review(ReviewHarness.Changed("Branch/Branch.cs"), ReviewHarness.Changed("Broken/Broken.cs"));

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            Assert.Equal("Branch/Branch.cs", Assert.Single(review.Findings).File);
            Assert.Equal(_failedBroken, FailedBuilds(review.Coverage));
            Assert.Contains("never uses the network", BuildCoverage.SingleNamed(review.Coverage, "Broken (net11.0)").Reason, StringComparison.Ordinal);
            Assert.False(BuiltBrokenProject(fixture.Dotnet.Builds, buildsBefore));
        }
    }

    /// <summary>A changed source without an owning project leaves coverage incomplete.</summary>
    [Fact]
    public void UnownedSourceLeavesCoverageIncomplete()
    {
        using(var fixture = new FakeBuildFixture(TreeFiles.NoRules))
        {
            TreeFiles.Write(fixture.Tree, "Stray/Stray.cs", TreeFiles.SourceText);

            var review = fixture.Review(ReviewHarness.Changed("Stray/Stray.cs"));

            Assert.Equal(ExitCode.Incomplete, review.ExitCode);
            var entry = ReviewResults.SingleFailedCoverage(review.Coverage);

            Assert.Equal("Stray/Stray.cs", entry.What);
            Assert.Contains("no project compiles this file", entry.Reason, StringComparison.Ordinal);
            Assert.Empty(review.Findings);
        }

        // the same beside a project that does own another changed file
        var graph = new SelectorGraph(Path.Combine(TestPaths.Temp, "cf-selector"));
        var plan = graph.Select(false, _unownedChanges);

        Assert.Equal(_unownedSources, plan.NotCovered);
        Assert.True(ReviewsLibrary(plan));
    }

    /// <summary>An unavailable SDK leaves the review incomplete and explains how to proceed.</summary>
    /// <param name="caseName">The SDK failure to exercise.</param>
    [Theory]
    [MemberData(nameof(UnavailableSdks))]
    public void UnavailableSdkExplainsIncompleteReview(string caseName)
    {
        var scenario = NamedCases.Find(_unavailableSdks, caseName);

        using(var fixture = new FakeBuildFixture(TreeFiles.NoRules, Project("Library", "net9.0", _librarySources)))
        {
            fixture.Dotnet.VersionAnswer = new ProcessResult(scenario.ExitCode, string.Empty, scenario.Error);

            var review = fixture.Review(ReviewHarness.Changed("Library/Greeter.cs"));

            Assert.Equal(ExitCode.Incomplete, review.ExitCode);
            var reason = ReviewResults.SingleFailedCoverage(review.Coverage).Reason;

            Assert.Contains(scenario.MustSay, reason, StringComparison.Ordinal);
            Assert.DoesNotContain(scenario.MustNotSay, reason, StringComparison.Ordinal);
            Assert.Contains("Install", reason, StringComparison.Ordinal);
            Assert.Empty(fixture.Dotnet.Builds);
            Assert.Single(fixture.Dotnet.Requests);
        }
    }

    /// <summary>A build that names an external intermediate assembly leaves that assembly untouched.</summary>
    [Fact]
    public void ExternalIntermediateAssemblyIsUntouched()
    {
        using(var fixture = new FakeBuildFixture(TreeFiles.NoRules, ProjectWithExternalAssembly))
        {
            var decoy = ExternalAssembly(fixture.Root);

            TreeFiles.Write(fixture.Root, Path.Combine("tree-other", "obj", "Library.dll"), "sentinel");

            var result = fixture.RunToolchain(ReviewHarness.Changed("Library/Greeter.cs"));

            var entry = Assert.Single(result.Coverage);

            Assert.Equal(CoverageStatus.Failed, entry.Status);
            Assert.Contains("outside the private copy", entry.Reason, StringComparison.Ordinal);
            Assert.Contains("Library.dll", entry.Reason, StringComparison.Ordinal);
            Assert.Equal("sentinel", File.ReadAllText(decoy));
            Assert.Empty(fixture.Dotnet.Builds);
        }
    }

    /// <summary>A build with missing or unusable evidence cannot pass the review.</summary>
    /// <param name="caseName">The build evidence failure to exercise.</param>
    [Theory]
    [MemberData(nameof(MissingEvidence))]
    public void MissingBuildEvidenceCannotPass(string caseName)
    {
        var scenario = NamedCases.Find(_missingEvidence, caseName);

        using(var fixture = new FakeBuildFixture(TreeFiles.NoRules, Project("Library", "net9.0", _librarySources)))
        {
            var answer = scenario.ForeignRoot ? ForeignRootError() : new BuildAnswer(scenario.TimedOut ? -2 : 1, null, scenario.TimedOut, scenario.Output);

            fixture.Dotnet.BuildAnswerFor = new FixedBuildAnswer(answer).Answer;

            var review = fixture.Review(ReviewHarness.Changed("Library/Greeter.cs"));

            Assert.Equal(ExitCode.Incomplete, review.ExitCode);
            var entry = ReviewResults.SingleFailedCoverage(review.Coverage);

            Assert.Equal("Library (net9.0)", entry.What);
            Assert.Contains(scenario.MustSay, entry.Reason, StringComparison.Ordinal);
            Assert.Contains(scenario.MustAlsoSay, entry.Reason, StringComparison.Ordinal);
            Assert.Empty(review.Findings);
        }
    }

    /// <summary>A review excludes files outside the repository and refuses a log with no file inside it.</summary>
    [Fact]
    public void AFileFromOutsideTheRepositoryIsLeftOutAndALogAboutNoFileOfItIsRefused()
    {
        // a source file that a package adds to the compile lies in the user's package folder, not in the tree
        var foreign = Path.Combine(TestPaths.Temp, "cf-packages", "runner", "Reporters.cs");

        using(var fixture = new FakeBuildFixture(TreeFiles.NoRules, Project("Library", "net9.0", _librarySources)))
        {
            var log = new SarifLogText().Rule("CA1822", "warning", false).Result("CA1822", "warning", "Member can be static.", new SarifResultPlace(foreign, 3, 5)).Closing("any", 1);

            fixture.Dotnet.BuildAnswerFor = new FixedBuildAnswer(new BuildAnswer(0, log.ToString())).Answer;

            var review = fixture.Review(ReviewHarness.Changed("Library/Greeter.cs"));

            Assert.Equal(ExitCode.Passed, review.ExitCode);
            Assert.Empty(review.Findings);
            Assert.False(HasFailedCoverage(review.Coverage));

            var reader = new MeaningFactReader(Path.GetDirectoryName(Path.GetDirectoryName(fixture.FullPath("Library/Greeter.cs"))));
            var own = "D|" + fixture.FullPath("Library/Greeter.cs") + "|3|5|type|Library.Greeter|public|class";
            var packaged = "D|" + foreign + "|1|1|type|Runner.Reporters|internal|class";

            var facts = reader.Read(new string[] { own, packaged }, new string[] { ClosingOf(own, packaged) }, "Library", 1);

            Assert.Equal("Library/Greeter.cs", Assert.Single(facts.Declarations).File.Replace(Path.DirectorySeparatorChar, '/'));

            var refusal = (MeaningLogException)null;

            try
            {
                reader.Read(new string[] { packaged }, new string[] { ClosingOf(packaged) }, "Library", 1);
            }
            catch(MeaningLogException exception)
            {
                refusal = exception;
            }

            Assert.NotNull(refusal);
            Assert.Contains("no file inside the private copy", refusal.Message, StringComparison.Ordinal);
        }
    }

    private static string ClosingOf(params string[] factLines)
    {
        var ordered = new List<string>(factLines);

        StableSort.Sort(ordered, string.CompareOrdinal);

        var sorted = string.Join('\n', ordered);
        var checksum = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sorted))).ToLowerInvariant();

        return string.Join("|", "END", CF.Meaning.ClosingEntry.FormatVersion, "Library", "1", factLines.Length.ToString(CultureInfo.InvariantCulture), checksum);
    }

    /// <summary>A conditional rule reports breaches only for readings the compiler used.</summary>
    [Fact]
    public void ConditionalRuleUsesOnlyActualFileReadings()
    {
        var library = new FakeProject("Library/Library.csproj", new FakeUnit("net9.0", _librarySources, new List<string>()) { Defines = _net9Defines },
            new FakeUnit("net11.0", _librarySources, new List<string>()) { Defines = _net11Defines });

        using(var fixture = new FakeBuildFixture(TreeFiles.BracedIfRule, library))
        {
            fixture.Dotnet.SymbolSeparator = ",";
            TreeFiles.Write(fixture.Tree, "Library/Greeter.cs", SourceWithConditionalBreaches);

            var review = fixture.Review(ReviewHarness.Changed("Library/Greeter.cs"));

            var found = new List<Finding>(review.Findings);
            var lines = new List<int?>();
            var frameworks = new List<string>();
            var projects = new List<string>();

            StableSort.Sort(found, CompareFindingLines);

            foreach(var finding in found)
            {
                lines.Add(finding.Line);
                frameworks.Add(finding.TargetFramework);
                projects.Add(finding.Project);
            }

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            Assert.Equal(_conditionalLines, lines);

            foreach(var finding in found)
            {
                Assert.Equal("TEAM010", finding.RuleId);
            }

            Assert.Equal(_conditionalFrameworks, frameworks);
            Assert.Equal(_conditionalProjects, projects);

            // the source parses for every reading, the inactive #error included, and the file counts as reviewed
            var file = BuildCoverage.SingleNamed(review.Coverage, "Library/Greeter.cs");

            Assert.Equal(CoverageStatus.Reviewed, file.Status);
        }
    }

    /// <summary>A build retry retains new rule findings and real compiler errors.</summary>
    [Fact]
    public void RetryKeepsNewRuleFindingsAndRealCompileErrors()
    {
        using(var fixture = new FakeBuildFixture(TreeFiles.NoRules, Project("Library", "net9.0", _librarySources)))
        {
            var greeter = fixture.FullPath("Library/Greeter.cs");

            var first = new SarifLogText().Rule("IDE0044", "suggestion", false).Result("IDE0044", "error", "Make field readonly.", new SarifResultPlace(greeter, 5, 5)).Result("IDE0044", "error", "Make field readonly.", new SarifResultPlace(greeter, 12, 5)).Closing("Library", 1);
            var answers = new RetryBuildAnswer(new BuildAnswer(1, first.ToString()), CompileError(fixture, "Library/Greeter.cs", 7));

            fixture.Dotnet.BuildAnswerFor = answers.Answer;

            var changed = new ChangedFile
            {
                Path = "Library/Greeter.cs",
                Language = "csharp",
                Status = ChangeStatus.Modified,
                ChangedLines = new List<LineRange> { LineRange.ForLines(10, 20) }
            };
            var review = fixture.Review(changed);

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            Assert.Equal(_retriedFindings, FindingLines(review.Findings));

            foreach(var finding in review.Findings)
            {
                Assert.Equal(Severity.Block, finding.Severity);
            }

            Assert.Equal(2, fixture.Dotnet.Builds.Count);
            Assert.Equal(_retriedRules, fixture.Dotnet.Builds[1].LetThrough);
        }
    }

    /// <summary>A toolchain exception produces incomplete build coverage.</summary>
    [Fact]
    public void ToolchainExceptionBecomesIncompleteCoverage()
    {
        using(var fixture = new FakeBuildFixture(TreeFiles.NoRules, Project("Library", "net9.0", _librarySources)))
        {
            var inner = new CSharpLanguage(fixture.Dotnet, new SystemFileSystem(), new TestDataFolder(fixture.Data));
            var language = new ThrowingLanguage(inner);
            var harness = new ReviewHarness(new List<ILanguage> { language }, fixture.Data, new FolderSnapshots(fixture.Tree), new EmptyTreeGit());

            var review = harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
            {
                Label = "the change",
                BeforeTree = "tree-before",
                Tree = "tree-after",
                Files = new ChangedFile[] { ReviewHarness.Changed("Library/Greeter.cs") },
                Note = string.Empty
            }, new List<string>()));

            Assert.Equal(ExitCode.Incomplete, review.ExitCode);
            Assert.Empty(review.Findings);
            var entry = ReviewResults.SingleFailedCoverage(review.Coverage);

            Assert.Equal(CoverageKind.Build, entry.Kind);
            Assert.Contains("the build could not be run", entry.Reason, StringComparison.Ordinal);
        }
    }

    private static ProcessResult RestoreExceptBroken(string project)
    {
        if(string.CompareOrdinal(project, "Broken") == 0)
            return new ProcessResult(1, "error NU1101: Unable to find package Missing.Pkg. No packages exist with this id in source(s): x", string.Empty);

        return new ProcessResult(0, string.Empty, string.Empty);
    }

    private static bool BuiltBrokenProject(List<BuildCall> calls, int start)
    {
        for(var i = start; i < calls.Count; i++)
        {
            if(string.CompareOrdinal(calls[i].Project, "Broken") == 0)
                return true;
        }

        return false;
    }

    private static List<string> SortedFrameworks(string frameworks)
    {
        var sorted = new List<string>();
        var text = frameworks.AsSpan();

        foreach(var range in text.Split(", "))
        {
            sorted.Add(text[range].ToString());
        }

        StableSort.Sort(sorted, string.CompareOrdinal);

        return sorted;
    }

    private static bool ReviewsLibrary(BuildPlan plan)
    {
        foreach(var unit in plan.Order)
        {
            if(string.CompareOrdinal(unit.Label, "Library (net9.0)") == 0 && plan.ReviewedKeys.Contains(unit.Key))
                return true;
        }

        return false;
    }

    private static FakeProject[] ProjectWithExternalAssembly(string root)
    {
        var unit = new FakeUnit("net9.0", _librarySources, new List<string>())
        {
            IntermediateAssembly = ExternalAssembly(root)
        };

        return new FakeProject[] { new FakeProject("Library/Library.csproj", unit) };
    }

    private static string ExternalAssembly(string root)
    {
        // A sibling of the tree shares its name prefix but lies outside it.
        return Path.Combine(root, "tree-other", "obj", "Library.dll");
    }

    private static bool HasFailedCoverage(IReadOnlyList<Coverage> coverage)
    {
        foreach(var entry in coverage)
        {
            if(entry.Status == CoverageStatus.Failed)
                return true;
        }

        return false;
    }

    private static int CompareFindingLines(Finding left, Finding right)
    {
        return Nullable.Compare(left.Line, right.Line);
    }

    private static List<string> FindingLines(IReadOnlyList<Finding> findings)
    {
        var lines = new List<string>(findings.Count);

        foreach(var finding in findings)
        {
            lines.Add(finding.RuleId + "@" + finding.Line);
        }

        StableSort.Sort(lines, string.CompareOrdinal);

        return lines;
    }
}