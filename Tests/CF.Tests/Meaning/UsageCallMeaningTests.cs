using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Code;
using CF.Core.Review;
using CF.Tests.Meaning.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>Whether a use is a call, with which type arguments, and which parameters got an argument.</summary>
public sealed class UsageCallMeaningTests
{
    private const string _file = "Examples.cs";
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

    [Fact]
    public void CallsAreToldFromReferencesAndKeepTheirTypeArgumentsAndPassedParameters()
    {
        var artifacts = BuildChecksFixture.Read(_file, Source);

        var creation = CallAt(artifacts, 12, "Dictionary");

        Assert.Equal("System.String, System.Int32", BuildChecksFixture.Text(creation, "typeArguments"));
        Assert.Equal(string.Empty, BuildChecksFixture.Text(creation, "passedParameterTypes"));

        var guarded = CallAt(artifacts, 13, "Dictionary");

        Assert.Equal("System.Collections.Generic.IEqualityComparer<System.String>", BuildChecksFixture.Text(guarded, "passedParameterTypes"));

        var frozen = CallAt(artifacts, 15, "ToFrozenDictionary");

        Assert.Equal("System.String, System.String, System.Int32", BuildChecksFixture.Text(frozen, "typeArguments"));
        Assert.DoesNotContain("IEqualityComparer", BuildChecksFixture.Text(frozen, "passedParameterTypes"), StringComparison.Ordinal);

        var ordered = CallAt(artifacts, 16, "ToFrozenDictionary");

        Assert.Contains("System.Collections.Generic.IEqualityComparer<System.String>", BuildChecksFixture.Text(ordered, "passedParameterTypes"), StringComparison.Ordinal);

        // an argument that is the constant null, and a parameter left to its default, are not passed
        Assert.Equal(string.Empty, BuildChecksFixture.Text(CallAt(artifacts, 17, "Dictionary"), "passedParameterTypes"));
        Assert.Equal("System.Int32", BuildChecksFixture.Text(CallAt(artifacts, 18, "HashSet"), "passedParameterTypes"));
    }

    [Fact]
    public void ThePlaceOfATypeNameIsAReferenceAndNotACall()
    {
        var artifacts = BuildChecksFixture.Read(_file, Source);

        var names = BuildChecksFixture.OfType(artifacts, "usage").Where(usage => usage.Span.StartLine == 12 && BuildChecksFixture.Text(usage, "writtenName") == "Dictionary").ToList();

        var reference = Assert.Single(names);

        Assert.False(BuildChecksFixture.Flag(reference, "isCall"));
        Assert.Equal(string.Empty, BuildChecksFixture.Text(reference, "typeArguments"));
        Assert.Equal(string.Empty, BuildChecksFixture.Text(reference, "passedParameterTypes"));
        Assert.Contains(BuildChecksFixture.OfType(artifacts, "usage"), usage => usage.Span.StartLine == 12 && BuildChecksFixture.Flag(usage, "isCall"));
    }

    [Fact]
    public void TwoCallsToTheSameConstructorInOneMemberKeepTheirOwnDetails()
    {
        var artifacts = BuildChecksFixture.Read(_file, Source);

        var calls = BuildChecksFixture.OfType(artifacts, "usage").Where(usage => BuildChecksFixture.Flag(usage, "isCall") && BuildChecksFixture.Text(usage, "target") == "System.Collections.Generic.Dictionary<TKey, TValue>").ToList();

        // four creations of a dictionary, each with what it was passed
        Assert.Equal(4, calls.Count);
        var expectedLines = new[] { 12, 13, 14, 17 };

        Assert.Equal(expectedLines, calls.Select(call => call.Span.StartLine).ToArray());
        Assert.Equal(string.Empty, BuildChecksFixture.Text(calls[0], "passedParameterTypes"));
        Assert.NotEqual(string.Empty, BuildChecksFixture.Text(calls[1], "passedParameterTypes"));
    }

    [Fact]
    public void ARuleCanFindStringKeyedCollectionsMadeWithoutAComparer()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [_file] = Source };
        var analysis = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-comparer"), sources, new CompileSettings());
        const string rule = /*lang=json,strict*/ """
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
        var expectedLines = new[] { 12, 15, 17 };

        Assert.Equal(expectedLines, findings.Select(finding => finding.Line ?? 0).Distinct().Order().ToArray());
    }

    [Fact]
    public void AddingARuleOnTheNewUsagePropertiesRequiresTheCoverageVersion()
    {
        foreach(var condition in new[] { "isCall=true", "typeArguments~System.String*", "passedParameterTypes~*Comparer*" })
        {
            using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
            {

                var added = fixture.Commands.Run("rules", "add", "R", "--for", "usage", "--title", "Rule", "--require", condition);

                Assert.Equal(ExitCode.Passed, added.ExitCode);
                Assert.Equal("1.0.0.8", fixture.Settings().Requires);
            }
        }
    }

    private static Artifact CallAt(IReadOnlyList<Artifact> artifacts, int line, string targetPart)
    {
        var found = BuildChecksFixture.OfType(artifacts, "usage").Where(usage => usage.Span.StartLine == line && BuildChecksFixture.Flag(usage, "isCall") && BuildChecksFixture.Text(usage, "target").Contains(targetPart, StringComparison.Ordinal)).ToList();

        return Assert.Single(found);
    }
}