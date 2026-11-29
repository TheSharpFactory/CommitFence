using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Texts;
using CF.Tests.Meaning.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>
/// The rules that need to know what the code refers to, judged over code compiled in memory with the analyzer of CommitFence.
/// </summary>
public sealed class MeaningRuleTests
{
    private static string Clock { get; } = """
        using System;
        using static System.DateTime;

        namespace Shop.Domain;

        public class Clock
        {
            public System.DateTime Direct()
            {
                return System.DateTime.Now; // hit
            }

            public DateTime Plain()
            {
                return DateTime.Now; // hit
            }

            public DateTime Static()
            {
                return Now; // hit
            }

            public int Chained()
            {
                return System.DateTime.Now.Year; // hit
            }
        }

        """;

    private static string Lookalike { get; } = """
        namespace Shop.Own;

        public class DateTime
        {
            public static int Now
            {
                get { return 1; }
            }
        }

        public class User
        {
            public int Use()
            {
                return DateTime.Now; // miss
            }
        }

        """;

    private static string FileUse { get; } = """
        using System.IO;

        namespace Shop.Placed;

        public class Reader
        {
            public string Read(string path)
            {
                return File.ReadAllText(path); // hit
            }
        }

        """;

    private static string PartialPublicA { get; } = """
        namespace Shop.Domain;

        public partial class Wide
        {
        }

        """;

    private static string PartialPublicB { get; } = """
        namespace Shop.Domain;

        partial class Wide
        {
            protected void Extend()
            {
            }
        }

        """;

    private static string PartialInternalA { get; } = """
        namespace Shop.Domain;

        internal partial class Hidden
        {
        }

        """;

    private static string PartialInternalB { get; } = """
        namespace Shop.Domain;

        partial class Hidden
        {
            internal void Quiet() // hit
            {
            }
        }

        """;

    private static string KeysBase { get; } = """
        namespace Shop.Domain;

        public class KeysBase
        {
            protected virtual void OnKeyDown(int key)
            {
            }

            internal virtual void Measure()
            {
            }
        }

        """;

    private static string Keys { get; } = """
        namespace Shop.Domain;

        internal class Keys : KeysBase
        {
            protected override void OnKeyDown(int key)
            {
            }

            internal override void Measure()
            {
            }

            protected void Helper() // hit
            {
            }

            public void Open()
            {
            }

            private void Close()
            {
            }
        }

        """;

    private static List<string> HitsOf(string path, string text, string marker, bool withColumn)
    {
        var lines = TextPieces.PiecesOf(text, '\n');
        var hits = new List<string>();

        for(var i = 0; i < lines.Count; i++)
        {
            if(lines[i].EndsWith("// hit", StringComparison.Ordinal))
                hits.Add(path + ":" + (i + 1) + (withColumn ? ":" + (lines[i].AsSpan().IndexOf(marker, StringComparison.Ordinal) + 1) : string.Empty));
        }

        return hits;
    }

    /// <summary>Usage rules match resolved members and types only within their scope.</summary>
    [Fact]
    public void UsageRulesMatchResolvedMembersAndTypesWithinScope()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Domain/Clock.cs"] = Clock,
            ["Domain/Own.cs"] = Lookalike,
            ["Core/Reader.cs"] = FileUse,
            ["Other/Reader.cs"] = FileUse.Replace("Shop.Placed", "Shop.Other", StringComparison.Ordinal)
        };
        var analysis = MeaningCompiler.Analyze("Shop", Path.Combine(TestPaths.Temp, "cf-meaning-usage"), sources);

        var findings = new MeaningHarness().RuleFindings(MeaningSettings.Rules(MeaningSettings.ClockRule, MeaningSettings.FileApiRule), analysis);

        // each use of Now is one finding, at the member and not at the type before it; the type of the same name that is the team's own is not the clock
        var clock = ClockFindings(findings);
        var expectedClock = HitsOf("Domain/Clock.cs", Clock, "Now", true);

        StableSort.Sort(expectedClock, string.CompareOrdinal);

        Assert.Equal(expectedClock, clock);

        // the file API is forbidden inside the path of the rule and nowhere else
        var fileApi = FileApiFindings(findings);

        Assert.Equal(HitsOf("Core/Reader.cs", FileUse, "File", false), fileApi);
    }

    /// <summary>Method rules use the combined accessibility of partial types and respect overrides.</summary>
    [Fact]
    public void MethodRuleUsesCombinedPartialAccessibilityAndRespectsOverrides()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Domain/PartA.cs"] = PartialPublicA,
            ["Domain/PartB.cs"] = PartialPublicB,
            ["Domain/HiddenA.cs"] = PartialInternalA,
            ["Domain/HiddenB.cs"] = PartialInternalB,
            ["Domain/KeysBase.cs"] = KeysBase,
            ["Domain/Keys.cs"] = Keys
        };
        var analysis = MeaningCompiler.Analyze("Shop", Path.Combine(TestPaths.Temp, "cf-meaning-methods"), sources);

        var findings = new MeaningHarness().RuleFindings(MeaningSettings.Rules(MeaningSettings.MethodAccessRule), analysis);

        // read from one file alone, the second part of Wide looks internal and its method protected; only the whole type is public
        var expected = HitsOf("Domain/HiddenB.cs", PartialInternalB, string.Empty, false);

        expected.AddRange(HitsOf("Domain/Keys.cs", Keys, string.Empty, false));
        StableSort.Sort(expected, string.CompareOrdinal);

        Assert.Equal(expected, MeaningFindingLocations.OrderedLines(findings));

        foreach(var finding in findings)
        {
            Assert.Equal("TEAM011", finding.RuleId);
        }
    }

    private static List<string> ClockFindings(IReadOnlyList<Finding> findings)
    {
        var locations = new List<string>();

        foreach(var finding in findings)
        {
            if(string.CompareOrdinal(finding.RuleId, "TEAM012") == 0)
                locations.Add($"{finding.File}:{finding.Line}:{finding.Column}");
        }

        StableSort.Sort(locations, string.CompareOrdinal);

        return locations;
    }

    private static List<string> FileApiFindings(IReadOnlyList<Finding> findings)
    {
        var locations = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach(var finding in findings)
        {
            if(string.CompareOrdinal(finding.RuleId, "TEAM013") != 0)
                continue;

            var location = $"{finding.File}:{finding.Line}";

            if(seen.Add(location))
                locations.Add(location);
        }

        return locations;
    }
}