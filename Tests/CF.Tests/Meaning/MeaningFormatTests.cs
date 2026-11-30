using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CF.Core.Collections;
using CF.Core.Texts;
using CF.Tests.Meaning.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>
/// Switches that builds of one file compile differently.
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
}