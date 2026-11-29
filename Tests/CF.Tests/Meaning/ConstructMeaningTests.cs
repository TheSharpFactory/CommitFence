using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Review;
using CF.Tests.Meaning.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>What the build says of a comparison with null and of a member reached through this.</summary>
public sealed class ConstructMeaningTests
{
    private static readonly string[] _wideSymbols = { "WIDE" };
    private static readonly string[] _extraSymbols = { "EXTRA" };

    private const string _file = "Examples.cs";
    private static string NullComparisons { get; } = """
        namespace Examples;

        internal sealed class Example<T>
        {
            public int Run(int? number, string text, T item, int plain)
            {
                var count = 0;
                if(number == null) count++;
                if(text != null) count++;
                if(null == item) count++;
                if(plain == null) count++;
                var spare = text ?? "none";
                return count + spare.Length;
            }
        }
        """;
    private static string ThisAccess { get; } = """
        namespace Examples;

        internal static class Extensions
        {
            public static int Twice(this Example example)
            {
                return 2;
            }
        }

        internal sealed class Example
        {
            private int _field;

            public int Property { get; set; }

            public event System.Action? Changed;

            public int Run()
            {
                this._field = 1;
                this.Property = 2;
                var method = this.Method();
                var extension = this.Twice();
                this.Changed += Handle;
                return method + extension;
            }

            private int Method()
            {
                return 1;
            }

            private void Handle()
            {
            }
        }
        """;
    private static string Builds { get; } = """
        namespace Examples;

        internal sealed class Example
        {
        #if WIDE
            private int Value;
        #else
            private int Value { get; set; }
        #endif

            public int Run()
            {
        #if WIDE
                int? maybe = 1;
        #else
                string? maybe = "a";
        #endif
                this.Value = 1;
                if(maybe == null) return 0;

                return this.Value;
            }
        }
        """;
    private static string SwitchedOff { get; } = """
        namespace Examples;

        internal sealed class Example
        {
            public int Run(string? text, int? number)
            {
                var spare = text ?? "none";
        #if EXTRA
                if(text == null) return 1;
                var own = this.Run(text, number);
                var other = text ?? "more";
        #endif
                return spare.Length;
            }
        }
        """;

    [Fact]
    public void NullComparisonsSayWhatTheOtherSideIs()
    {
        var artifacts = BuildChecksFixture.Read(_file, NullComparisons);

        var comparisons = BuildChecksFixture.Constructs(artifacts, "null-comparison");

        Assert.Equal(4, comparisons.Count);
        Assert.Equal(8, comparisons[0].Span.StartLine);
        Assert.Equal("nullable-value", BuildChecksFixture.Text(comparisons[0], "operandKind"));
        Assert.Equal(9, comparisons[1].Span.StartLine);
        Assert.Equal("reference", BuildChecksFixture.Text(comparisons[1], "operandKind"));
        Assert.Equal(10, comparisons[2].Span.StartLine);
        Assert.Equal("type-parameter", BuildChecksFixture.Text(comparisons[2], "operandKind"));
        Assert.Equal(11, comparisons[3].Span.StartLine);
        Assert.Equal("other", BuildChecksFixture.Text(comparisons[3], "operandKind"));
        Assert.All(comparisons, comparison => Assert.Equal("none", BuildChecksFixture.Text(comparison, "memberKind")));
    }

    [Fact]
    public void EveryConstructCarriesBothMeaningPropertiesAndNoneWhenTheyDoNotApply()
    {
        var artifacts = BuildChecksFixture.Read(_file, NullComparisons);

        var coalesce = Assert.Single(BuildChecksFixture.Constructs(artifacts, "coalesce"));

        Assert.Equal("none", BuildChecksFixture.Text(coalesce, "operandKind"));
        Assert.Equal("none", BuildChecksFixture.Text(coalesce, "memberKind"));
        foreach(var construct in BuildChecksFixture.OfType(artifacts, "construct"))
        {
            Assert.NotNull(construct.FindProperty("operandKind"));
            Assert.NotNull(construct.FindProperty("memberKind"));
        }
    }

    [Fact]
    public void ThisAccessSaysWhatTheMemberIsAndTellsExtensionMethodsFromMethods()
    {
        var artifacts = BuildChecksFixture.Read(_file, ThisAccess);

        var accesses = BuildChecksFixture.Constructs(artifacts, "this-access");

        Assert.Equal(5, accesses.Count);
        Assert.Equal("field", BuildChecksFixture.Text(accesses[0], "memberKind"));
        Assert.Equal("property", BuildChecksFixture.Text(accesses[1], "memberKind"));
        Assert.Equal("method", BuildChecksFixture.Text(accesses[2], "memberKind"));
        Assert.Equal("extension-method", BuildChecksFixture.Text(accesses[3], "memberKind"));
        Assert.Equal("event", BuildChecksFixture.Text(accesses[4], "memberKind"));
        Assert.All(accesses, access => Assert.Equal("none", BuildChecksFixture.Text(access, "operandKind")));
    }

    [Fact]
    public void BuildsThatDisagreeGiveOneConstructForEachAnswerInAFixedOrder()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [_file] = Builds };
        var plain = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-disagree"), sources, new CompileSettings());
        var wide = MeaningCompiler.AnalyzeWith("ExamplesWide", Path.Combine(TestPaths.Temp, "cf-meaning-disagree"), sources, new CompileSettings { Symbols = _wideSymbols });

        var artifacts = BuildChecksFixture.Read(sources, _file, new[] { plain, wide }, Array.Empty<string>());

        var comparisons = BuildChecksFixture.Constructs(artifacts, "null-comparison");
        var expectedOperands = new[] { "nullable-value", "reference" };

        Assert.Equal(expectedOperands, comparisons.Select(comparison => BuildChecksFixture.Text(comparison, "operandKind")).ToArray());
        var accesses = BuildChecksFixture.Constructs(artifacts, "this-access");
        var expectedMembers = new[] { "field", "property", "field", "property" };

        Assert.Equal(expectedMembers, accesses.Select(access => BuildChecksFixture.Text(access, "memberKind")).ToArray());
        Assert.Equal(accesses[0].Span.StartLine, accesses[1].Span.StartLine);
        Assert.Equal(accesses[2].Span.StartLine, accesses[3].Span.StartLine);
    }

    [Fact]
    public void ARuleJudgesEachBuildAndTheBuildThatBreaksItGivesOneFinding()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [_file] = Builds };
        var plain = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-disagree-rule"), sources, new CompileSettings());
        var wide = MeaningCompiler.AnalyzeWith("ExamplesWide", Path.Combine(TestPaths.Temp, "cf-meaning-disagree-rule"), sources, new CompileSettings { Symbols = _wideSymbols });
        const string rule = /*lang=json,strict*/ """
            {
                "id": "NC1",
                "language": "csharp",
                "for": "construct",
                "severity": "block",
                "title": "Compare a nullable value with HasValue",
                "where": { "kind": "null-comparison" },
                "require": { "operandKind": ["reference", "type-parameter", "other"] }
            }
            """;

        var findings = new MeaningHarness().RuleFindings(MeaningSettings.Rules(rule), new[] { plain, wide });

        // the build that makes the value an int? breaks the rule, the build that makes it a string obeys it: one finding
        var finding = Assert.Single(findings);

        Assert.Equal("NC1", finding.RuleId);
    }

    [Fact]
    public void ConstructsThatNoBuildCompiledAreLeftOutAndOthersAreKept()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [_file] = SwitchedOff };
        var withSwitchedOffCode = BuildChecksFixture.Read(sources, _file, new[] { MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-switched-off"), sources, new CompileSettings()) }, _extraSymbols);

        // the reader is given the symbol and finds the code under #if; the build did not compile it
        Assert.Empty(BuildChecksFixture.Constructs(withSwitchedOffCode, "null-comparison"));
        Assert.Empty(BuildChecksFixture.Constructs(withSwitchedOffCode, "this-access"));

        // a construct of another kind that no build compiled is kept, with none
        var coalesces = BuildChecksFixture.Constructs(withSwitchedOffCode, "coalesce");

        Assert.Equal(2, coalesces.Count);
        Assert.All(coalesces, coalesce => Assert.Equal("none", BuildChecksFixture.Text(coalesce, "operandKind")));
    }

    [Fact]
    public void AddingARuleOnTheNewConstructPropertiesRequiresTheCoverageVersion()
    {
        foreach(var condition in new[] { "operandKind=reference", "memberKind=field" })
        {
            using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
            {

                var added = fixture.Commands.Run("rules", "add", "R", "--for", "construct", "--title", "Rule", "--require", condition);

                Assert.Equal(ExitCode.Passed, added.ExitCode);
                Assert.Equal("1.0.0.8", fixture.Settings().Requires);
            }
        }
    }
}