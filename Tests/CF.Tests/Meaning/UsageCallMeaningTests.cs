using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Review;
using CF.Tests.Meaning.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>Whether a use is a call, with which type arguments, and which parameters got an argument.</summary>
public sealed class UsageCallMeaningTests
{
    private static string ExampleFile { get; } = "Examples.cs";
    private static string Source { get; } = """
        using System;
        using System.Collections.Frozen;
        using System.Collections.Generic;
        using System.Linq;

        namespace Examples;

        internal sealed class Example
        {
            public void Run(IEnumerable<string> keys)
            {
                var unguarded = new Dictionary<string, int>();
                var guarded = new Dictionary<string, int>(StringComparer.Ordinal);
                var numeric = new Dictionary<int, int>();
                var frozen = keys.ToFrozenDictionary(key => key, key => 1);
                var ordered = keys.ToFrozenDictionary(key => key, key => 1, StringComparer.Ordinal);
                var nothing = new Dictionary<string, int>(comparer: null);
                var set = new HashSet<string>(capacity: 4);
            }
        }
        """;

    /// <summary>Calls retain their type arguments and passed parameters separately from references.</summary>
    [Fact]
    public void CallsAreToldFromReferencesAndKeepTheirTypeArgumentsAndPassedParameters()
    {
        var artifacts = BuildChecksFixture.Read(ExampleFile, Source);

        var creation = BuildChecksFixture.CallAt(artifacts, 12, "Dictionary");

        Assert.Equal("System.String, System.Int32", BuildChecksFixture.Text(creation, "typeArguments"));
        Assert.Equal(string.Empty, BuildChecksFixture.Text(creation, "passedParameterTypes"));

        var guarded = BuildChecksFixture.CallAt(artifacts, 13, "Dictionary");

        Assert.Equal("System.Collections.Generic.IEqualityComparer<System.String>", BuildChecksFixture.Text(guarded, "passedParameterTypes"));

        var frozen = BuildChecksFixture.CallAt(artifacts, 15, "ToFrozenDictionary");

        Assert.Equal("System.String, System.String, System.Int32", BuildChecksFixture.Text(frozen, "typeArguments"));
        Assert.DoesNotContain("IEqualityComparer", BuildChecksFixture.Text(frozen, "passedParameterTypes"), StringComparison.Ordinal);

        var ordered = BuildChecksFixture.CallAt(artifacts, 16, "ToFrozenDictionary");

        Assert.Contains("System.Collections.Generic.IEqualityComparer<System.String>", BuildChecksFixture.Text(ordered, "passedParameterTypes"), StringComparison.Ordinal);

        // an argument that is the constant null, and a parameter left to its default, are not passed
        Assert.Equal(string.Empty, BuildChecksFixture.Text(BuildChecksFixture.CallAt(artifacts, 17, "Dictionary"), "passedParameterTypes"));
        Assert.Equal("System.Int32", BuildChecksFixture.Text(BuildChecksFixture.CallAt(artifacts, 18, "HashSet"), "passedParameterTypes"));
    }

    /// <summary>The place where a type name appears is recorded as a reference.</summary>
    [Fact]
    public void ThePlaceOfATypeNameIsAReferenceAndNotACall()
    {
        var artifacts = BuildChecksFixture.Read(ExampleFile, Source);

        var names = new List<Artifact>();

        foreach(var usage in BuildChecksFixture.OfType(artifacts, "usage"))
        {
            if(usage.Span.StartLine == 12 && string.CompareOrdinal(BuildChecksFixture.Text(usage, "writtenName"), "Dictionary") == 0)
                names.Add(usage);
        }

        var reference = Assert.Single(names);

        Assert.False(BuildChecksFixture.Flag(reference, "isCall"));
        Assert.Equal(string.Empty, BuildChecksFixture.Text(reference, "typeArguments"));
        Assert.Equal(string.Empty, BuildChecksFixture.Text(reference, "passedParameterTypes"));
        Assert.True(HasCallOnLine(artifacts, 12));
    }

    /// <summary>Calls to the same constructor within a member keep their own argument details.</summary>
    [Fact]
    public void TwoCallsToTheSameConstructorInOneMemberKeepTheirOwnDetails()
    {
        var artifacts = BuildChecksFixture.Read(ExampleFile, Source);

        var calls = new List<Artifact>();
        var lines = new List<int>();

        foreach(var usage in BuildChecksFixture.OfType(artifacts, "usage"))
        {
            if(!BuildChecksFixture.Flag(usage, "isCall"))
                continue;

            if(string.CompareOrdinal(BuildChecksFixture.Text(usage, "target"), "System.Collections.Generic.Dictionary<TKey, TValue>") != 0)
                continue;

            calls.Add(usage);
            lines.Add(usage.Span.StartLine);
        }

        // four creations of a dictionary, each with what it was passed
        Assert.Equal(4, calls.Count);
        var expectedLines = new int[] { 12, 13, 14, 17 };

        Assert.Equal(expectedLines, lines);
        Assert.Equal(string.Empty, BuildChecksFixture.Text(calls[0], "passedParameterTypes"));
        Assert.NotEqual(string.Empty, BuildChecksFixture.Text(calls[1], "passedParameterTypes"));
    }

    /// <summary>A meaning rule finds string-keyed collections created without a comparer.</summary>
    [Fact]
    public void ARuleCanFindStringKeyedCollectionsMadeWithoutAComparer()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [ExampleFile] = Source };
        var analysis = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-comparer"), sources, new CompileSettings());
        var rule = /*lang=json,strict*/ """
            {
                "id": "CR27",
                "language": "csharp",
                "for": "usage",
                "severity": "block",
                "title": "A string-keyed collection takes a comparer",
                "where": {
                    "isCall": true,
                    "target": ["System.Collections.Generic.Dictionary<TKey, TValue>", "System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary<TSource, TKey, TElement>"],
                    "typeArguments": { "matches": "System.String*" }
                },
                "require": { "passedParameterTypes": { "matches": "*IEqualityComparer*" } }
            }
            """;

        var findings = new MeaningHarness().RuleFindings(MeaningSettings.Rules(rule), analysis);

        // new Dictionary<string, int>() on line 12, ToFrozenDictionary with no comparer on line 15, and the null comparer on line 17
        var expectedLines = new int[] { 12, 15, 17 };

        var seen = new HashSet<int>();

        foreach(var finding in findings)
        {
            seen.Add(finding.Line.GetValueOrDefault());
        }

        var lines = new List<int>(seen);

        StableSort.Sort(lines, CompareLines);

        Assert.Equal(expectedLines, lines);
    }

    /// <summary>A rule using the new usage properties requires the version that introduced them.</summary>
    [Fact]
    public void AddingARuleOnTheNewUsagePropertiesRequiresTheCoverageVersion()
    {
        foreach(var condition in new string[] { "isCall=true", "typeArguments~System.String*", "passedParameterTypes~*Comparer*" })
        {
            using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
            {

                var added = fixture.Commands.Run("rules", "add", "R", "--for", "usage", "--title", "Rule", "--require", condition);

                Assert.Equal(ExitCode.Passed, added.ExitCode);
                Assert.Equal("1.0.0.8", fixture.Settings().Requires);
            }
        }
    }

    private static bool HasCallOnLine(IReadOnlyList<Artifact> artifacts, int line)
    {
        foreach(var usage in BuildChecksFixture.OfType(artifacts, "usage"))
        {
            if(usage.Span.StartLine == line && BuildChecksFixture.Flag(usage, "isCall"))
                return true;
        }

        return false;
    }

    private static int CompareLines(int left, int right)
    {
        return left.CompareTo(right);
    }
}