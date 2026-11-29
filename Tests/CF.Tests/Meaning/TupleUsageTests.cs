using System;
using System.Collections.Generic;
using System.IO;
using CF.Tests.Meaning.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>
/// Checks where a rule on tuple types reports a finding.
/// </summary>
public sealed class TupleUsageTests
{
    private static string TupleRule { get; } = /*lang=json,strict*/ """
        {
            "id": "TupleUsage",
            "language": "csharp",
            "for": "usage",
            "severity": "block",
            "title": "Tuple type",
            "where": { "target": { "matches": "(*)" } },
            "forbid": true
        }
        """;

    /// <summary>
    /// A tuple written as a dictionary key is one finding, at its opening parenthesis: the dictionary and its indexer
    /// on the same line carry the same tuple and add none.
    /// </summary>
    [Fact]
    public void ATupleWrittenAsAKeyIsOneFindingAtTheTuple()
    {
        AssertFinding("""
            using System.Collections.Generic;
            class Example
            {
                void Save(Dictionary<(int, int), string> entries)
                {
                    entries[(1, 2)] = "value";
                }
            }
            """, 6, 17);
    }

    /// <summary>
    /// A local whose tuple type is inferred is still found, once, at the first use on its line.
    /// </summary>
    [Fact]
    public void AnInferredTupleLocalIsOneFindingAtTheFirstUse()
    {
        AssertFinding("""
            class Example
            {
                void Read()
                {
                    var pair = MakePair();
                }
                (int, int) MakePair() { return (1, 2); }
            }
            """, 5, 9);
    }

    /// <summary>
    /// A tuple type written in a declaration that does nothing else is found at its opening parenthesis.
    /// </summary>
    [Fact]
    public void ATupleTypeWrittenInADeclarationIsOneFinding()
    {
        AssertFinding("""
            class Example
            {
                void Read()
                {
                    (int, int) pair;
                }
            }
            """, 5, 9);
    }

    /// <summary>
    /// A line without tuple syntax that names a tuple several times (a loop over a list of tuples) is one finding.
    /// </summary>
    [Fact]
    public void SeveralUsesOfATupleOnOneLineAreOneFinding()
    {
        AssertFinding("""
            using System.Collections.Generic;
            class Example
            {
                int Sum(List<(int, int)> pairs)
                {
                    var sum = 0;
                    foreach(var pair in pairs)
                        sum += pair.Item1;
                    return sum;
                }
            }
            """, 7, 9);
    }

    /// <summary>
    /// A declaration that writes the tuple type and creates the value on the same line is one finding, at the type.
    /// </summary>
    [Fact]
    public void AWrittenTupleTypeWinsOverAnEarlierUseOnItsLine()
    {
        AssertFinding("""
            using System.Collections.Generic;
            class Example
            {
                private readonly Dictionary<(string Tree, string Path), string> _sources = new();
            }
            """, 4, 33);
    }

    private static void AssertFinding(string source, int line, int column)
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { ["Example.cs"] = source };
        var analysis = MeaningCompiler.Analyze("Example", Path.Combine(TestPaths.Temp, "cf-tuple-usage"), sources);
        var findings = new MeaningHarness().RuleFindings(MeaningSettings.Rules(TupleRule), analysis);
        var count = 0;

        foreach(var finding in findings)
        {
            if(finding.Line != line)
                continue;

            Assert.Equal(column, finding.Column);
            count++;
        }

        Assert.Equal(1, count);
    }
}