using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Review;
using CF.Languages.CSharp.Reader;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// What a method and a property say about being an explicit interface implementation, and the rules on access modifiers that
/// leave such a member out: C# allows it no access modifier, so no person can write one there.
/// </summary>
public sealed class ExplicitInterfaceImplementationTests
{
    private static string Source { get; } = """
        using System;
        using System.Collections;

        namespace Sample;

        public sealed class Meter : IDisposable, IGauge, IList
        {
            public void Reset()
            {
            }

            void IDisposable.Dispose()
            {
            }

            public int Count { get; }

            int IGauge.Value { get; }

            object IList.this[int index]
            {
                get { return null; }
            }
        }
        """;

    private static string Members { get; } = """
        class Meter : IDisposable, IGauge
        {
            void Reset()
            {
            }

            void IDisposable.Dispose()
            {
            }

            int Count { get; }

            int IGauge.Value { get; }
        }
        """;

    private static string MethodRule { get; } = /*lang=json,strict*/ """
        {
            "id": "M-1",
            "language": "csharp",
            "for": "method",
            "severity": "block",
            "title": "A method writes its access modifier",
            "where": { "containingType": { "not": "interface" }, "isPartial": false, "isExplicitInterfaceImplementation": false },
            "require": { "writtenAccess": { "not": "none" } }
        }
        """;

    private static string PropertyRule { get; } = /*lang=json,strict*/ """
        {
            "id": "P-1",
            "language": "csharp",
            "for": "property",
            "severity": "block",
            "title": "A property writes its access modifier",
            "where": { "containingType": { "not": "interface" }, "isExplicitInterfaceImplementation": false },
            "require": { "writtenAccess": { "not": "none" } }
        }
        """;

    private static readonly string[] _expectedFacts = new string[]
    {
        "method Reset: False",
        "method Dispose: True",
        "property Count: False",
        "property Value: True",
        "property this: True"
    };

    /// <summary>
    /// A method, a property and an indexer written with the name of their interface before their own say so; the ones written
    /// without it do not.
    /// </summary>
    [Fact]
    public void AMemberSaysWhetherItIsAnExplicitInterfaceImplementation()
    {
        var artifacts = new CSharpCodeReader().Read(new CodeFile("src/Meter.cs", "csharp", Source));
        var facts = new List<string>();

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, "method") != 0 && string.CompareOrdinal(artifact.Type, "property") != 0)
                continue;

            var found = artifact.FindProperty("isExplicitInterfaceImplementation");

            Assert.NotNull(found);
            facts.Add($"{artifact.Type} {artifact.FindProperty("name").Value.Text}: {found.Value.Flag}");
        }

        Assert.Equal(_expectedFacts, facts);
    }

    /// <summary>
    /// The rule on access modifiers, with the explicit interface implementations left out, reports the member written without
    /// an access and leaves the one written with the name of its interface alone.
    /// </summary>
    /// <param name="ruleId">The rule that is tried.</param>
    /// <param name="brokenAt">Where the one member that breaks it starts.</param>
    [Theory]
    [InlineData("M-1", "stdin(3,5): breaks it")]
    [InlineData("P-1", "stdin(11,5): breaks it")]
    public void AnExplicitInterfaceImplementationIsLeftOutOfTheRuleOnAccess(string ruleId, string brokenAt)
    {
        using(var fixture = RulesFixture.Canonical(MethodRule, PropertyRule))
        {
            var result = fixture.Commands.RunWithInput(Members, "rules", "try", ruleId);

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Contains(brokenAt, result.Output, StringComparison.Ordinal);
            Assert.Contains("1 breaks it, 0 follows it, 1 not covered.", result.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A rule that asks whether a method or a property is an explicit interface implementation raises <c>requires</c> to
    /// 1.0.0.14, the first version that knows it.
    /// </summary>
    /// <param name="artifactType">The type the rule is for.</param>
    [Theory]
    [InlineData("method")]
    [InlineData("property")]
    public void ARuleOnExplicitInterfaceImplementationsAsksForVersion10014(string artifactType)
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "R", "--for", artifactType, "--title", "Rule", "--require", "isExplicitInterfaceImplementation=false");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.14", fixture.Settings().Requires);
        }
    }
}