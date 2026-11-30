using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Texts;
using CF.Languages.CSharp.Meaning;
using CF.Languages.CSharp.Reader;
using CF.Tests.Meaning.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>
/// Switches that builds of one file compile differently, and the format of the facts the builds write and the answers
/// kept from them.
/// </summary>
public sealed class MeaningFormatTests
{
    private static readonly string[] _expectedRules = new string[] { "TEAM011", "TEAM012" };

    private static string ExampleFile { get; } = "Examples.cs";
    private static string Switch { get; } = """
        namespace Examples;

        internal sealed class Example
        {
            public int Run()
            {
        #if WIDE
                string value = "a";
        #else
                int value = 1;
        #endif
                switch(value)
                {
                    default:
                        return 0;
                }
            }
        }
        """;
    private static readonly string[] _wideSymbols = { "WIDE" };

    private static string Uses { get; } = """
        using System.Collections.Generic;

        namespace Examples;

        internal sealed class Example
        {
            private const int Limit = 3;

            public int Run(int? number)
            {
                var map = new Dictionary<string, int>();
                if(number == null) return Limit;

                return this.Count(map);
            }

            private int Count(Dictionary<string, int> map)
            {
                return map.Count;
            }
        }
        """;

    /// <summary>Existing rules report the same findings in sources with null comparisons, this, constants and dictionaries.</summary>
    [Fact]
    public void RulesThatUseNoNewPropertyFindWhatTheyFoundBeforeInCodeWithNullComparisonsThisConstsAndDictionaries()
    {
        var source = """
            using System;
            using System.Collections.Generic;

            namespace Shop.Domain;

            internal class Gadget
            {
                private const int Limit = 3;

                public int Number;

                protected void Helper() // hit
                {
                }

                public int Run(int? value)
                {
                    var map = new Dictionary<string, int>();
                    if(value == null) return this.Number + Limit;

                    return DateTime.Now.Year + map.Count; // hit
                }
            }
            """;
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { ["Domain/Gadget.cs"] = source };
        var analysis = MeaningCompiler.AnalyzeWith("Shop", Path.Combine(TestPaths.Temp, "cf-meaning-unchanged"), sources, new CompileSettings());

        var findings = new MeaningHarness().RuleFindings(MeaningSettings.Rules(MeaningSettings.MethodAccessRule, MeaningSettings.ClockRule), analysis);

        var lines = TextPieces.PiecesOf(source, '\n');
        var expected = new List<string>();

        for(var i = 0; i < lines.Count; i++)
        {
            if(lines[i].EndsWith("// hit", StringComparison.Ordinal))
                expected.Add((i + 1).ToString(CultureInfo.InvariantCulture));
        }

        var actual = new List<string>();
        var rules = new List<string>();

        foreach(var finding in findings)
        {
            actual.Add(finding.Line.GetValueOrDefault().ToString(CultureInfo.InvariantCulture));
            rules.Add(finding.RuleId);
        }

        StableSort.Sort(actual, string.CompareOrdinal);
        StableSort.Sort(rules, string.CompareOrdinal);

        Assert.Equal(expected, actual);
        Assert.Equal(_expectedRules, rules);
    }

    /// <summary>Builds that disagree about a switch type produce one switch per kind and one finding.</summary>
    [Fact]
    public void BuildsThatSwitchOnDifferentTypesGiveOneSwitchForEachKindAndOneFinding()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [ExampleFile] = Switch };
        var integer = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-kinds"), sources, new CompileSettings());
        var text = MeaningCompiler.AnalyzeWith("ExamplesWide", Path.Combine(TestPaths.Temp, "cf-meaning-kinds"), sources, new CompileSettings { Symbols = _wideSymbols });

        var artifacts = BuildChecksFixture.Read(sources, ExampleFile, new MeaningAnalysis[] { integer, text }, Array.Empty<string>());

        var switches = BuildChecksFixture.OfType(artifacts, "switch-statement");
        var expectedKinds = new string[] { "integer", "string" };

        Assert.Equal(expectedKinds, BuildChecksFixture.Texts(switches, "governingKind"));
        Assert.Equal(switches[0].Span.StartLine, switches[1].Span.StartLine);

        // a rule that judges both kinds still reports the switch once
        var rule = /*lang=json,strict*/ """
            {
                "id": "CR16",
                "language": "csharp",
                "for": "switch-statement",
                "severity": "block",
                "title": "Switch on an enum",
                "where": { "governingKind": ["integer", "string"] },
                "forbid": true
            }
            """;
        var findings = new MeaningHarness().RuleFindings(MeaningSettings.Rules(rule), new MeaningAnalysis[] { integer, text });

        Assert.Single(findings);
    }

    /// <summary>A build that compiles one switch kind produces one switch artifact.</summary>
    [Fact]
    public void ABuildThatCompilesTheSwitchOneWayStillGivesOneSwitch()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [ExampleFile] = Switch };

        var artifacts = BuildChecksFixture.Read(sources, ExampleFile, new CompileSettings());

        var statement = Assert.Single(BuildChecksFixture.OfType(artifacts, "switch-statement"));

        Assert.Equal("integer", BuildChecksFixture.Text(statement, "governingKind"));
    }

    /// <summary>
    /// The analyzer closes its facts with format 4, and the reader refuses facts closed with the format before it and
    /// names both formats.
    /// </summary>
    [Fact]
    public void TheAnalyzerWritesFormatFourAndTheReaderRefusesFormatThree()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [ExampleFile] = Uses };
        var analysis = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-format"), sources, new CompileSettings());
        var reader = new MeaningFactReader(analysis.TreeFolder);

        Assert.StartsWith("END|4|", analysis.Closing, StringComparison.Ordinal);
        var old = analysis.Closing.Replace("END|4|", "END|3|", StringComparison.Ordinal);
        var refusal = (MeaningLogException)null;

        try
        {
            reader.Read(analysis.Facts, new string[] { old }, analysis.PartKey, analysis.Sources.Count);
        }
        catch(MeaningLogException exception)
        {
            refusal = exception;
        }

        Assert.NotNull(refusal);

        Assert.Contains("format 3", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("format 4", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Answers kept in format 4 come back with every fact, and a kept file whose closing entry says format 3 is not
    /// used.
    /// </summary>
    [Fact]
    public void KeptAnswersOfFormatFourComeBackWithTheNewFactsAndOfFormatThreeAreAMiss()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [ExampleFile] = Uses };
        var analysis = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-kept"), sources, new CompileSettings());
        var unit = new MeaningFactReader(analysis.TreeFolder).Read(analysis.Facts, new string[] { analysis.Closing }, analysis.PartKey, analysis.Sources.Count);

        using(var folder = new TestFolder())
        {
            var kept = new KeptAnswers(new SystemFileSystem(), new TestDataFolder(folder.Path));

            kept.Save("tree-key", analysis.TreeFolder, new UnitFacts[] { unit });
            var back = kept.Find("tree-key", analysis.TreeFolder, new string[] { analysis.PartKey });

            Assert.NotNull(back);
            var answers = MeaningAnswerBuilder.Build(back, new List<string>(), new List<string>(), new List<string>());
            var file = new CodeFile(ExampleFile, "csharp", Uses);
            var artifacts = new MeaningApplier(new MeaningIndex(answers)).Apply(file, new CSharpCodeReader().Read(file));

            Assert.Equal("nullable-value", BuildChecksFixture.Text(BuildChecksFixture.Constructs(artifacts, "null-comparison")[0], "operandKind"));
            Assert.Equal("method", BuildChecksFixture.Text(BuildChecksFixture.Constructs(artifacts, "this-access")[0], "memberKind"));
            Assert.False(BuildChecksFixture.Flag(BuildChecksFixture.OfType(artifacts, "field")[0], "neededAsConstant"));
            Assert.True(HasStringIntCall(artifacts));

            // the same file with its closing entry written in format 3 is not used
            var path = KeptFiles.FileOf(folder.Path, analysis.TreeFolder, "tree-key");

            KeptFiles.WriteJson(path, KeptFiles.ReadJson(path).Replace("END|4|", "END|3|", StringComparison.Ordinal));
            Assert.Null(kept.Find("tree-key", analysis.TreeFolder, new string[] { analysis.PartKey }));
        }
    }

    private static bool HasStringIntCall(IReadOnlyList<Artifact> artifacts)
    {
        foreach(var usage in BuildChecksFixture.OfType(artifacts, "usage"))
        {
            if(BuildChecksFixture.Flag(usage, "isCall") && string.CompareOrdinal(BuildChecksFixture.Text(usage, "typeArguments"), "System.String, System.Int32") == 0)
                return true;
        }

        return false;
    }
}